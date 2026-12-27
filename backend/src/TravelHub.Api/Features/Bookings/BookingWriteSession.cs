using System.Text.Json;
using System.Text.Json.Serialization;
using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Audit;

using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Bookings;

/// <summary>
/// One MySQL transaction for creating or changing an order. Disposing without <see cref="CommitAsync"/>
/// rolls everything back, including any seats reserved earlier in the same session.
/// </summary>
public sealed partial class BookingWriteSession(MySqlConnection connection, MySqlTransaction transaction)
    : IAsyncDisposable
{
    private const int DuplicateKeyError = 1062;
    private const int MaxCodeAttempts = 3;
    public static readonly JsonSerializerOptions SnapshotJson = new(JsonSerializerDefaults.Web);

    public async Task<bool> TryReserveSeatsAsync(ulong departureId, int seats, DateOnly today, CancellationToken ct)
    {
        // Single conditional UPDATE: the row lock makes concurrent bookings unable to oversell. A hidden tour
        // (not published) keeps its departures but takes no new orders, as its page is gone too.
        await using var command = Command($"""
            UPDATE tour_departures d SET d.reserved_seats = d.reserved_seats + @seats
            WHERE d.id = @id AND {DepartureSales.OnSaleSql}
                AND d.reserved_seats + @seats <= d.capacity
                AND EXISTS (SELECT 1 FROM tours t WHERE t.id = d.tour_id AND t.status = 'published')
            """);
        command.Parameters.AddWithValue("@seats", seats);
        command.Parameters.AddWithValue("@id", departureId);
        command.Parameters.AddWithValue("@today", today);
        return await command.ExecuteNonQueryAsync(ct) == 1;
    }

    public async Task ReleaseSeatsAsync(ulong departureId, int seats, CancellationToken ct)
    {
        await using var command = Command("""
            UPDATE tour_departures SET reserved_seats = reserved_seats - @seats
            WHERE id = @id AND reserved_seats >= @seats
            """);
        command.Parameters.AddWithValue("@seats", seats);
        command.Parameters.AddWithValue("@id", departureId);
        if (await command.ExecuteNonQueryAsync(ct) != 1)
            throw new InvalidOperationException("Reserved seat counter is lower than the seats being released.");
    }

    /// <summary>
    /// Cancels the departure itself, compare-and-set on its old status. Taken before any order of it is locked,
    /// the same order a new booking takes the two rows in.
    /// </summary>
    public async Task<bool> CancelDepartureAsync(ulong departureId, string fromStatus, string toStatus, string reason,
        CancellationToken ct)
    {
        await using var command = Command("""
            UPDATE tour_departures SET status = @to, cancel_reason = @reason, cancelled_at = UTC_TIMESTAMP(6)
            WHERE id = @id AND status = @from
            """);
        command.Parameters.AddWithValue("@to", toStatus);
        command.Parameters.AddWithValue("@reason", reason);
        command.Parameters.AddWithValue("@id", departureId);
        command.Parameters.AddWithValue("@from", fromStatus);
        return await command.ExecuteNonQueryAsync(ct) == 1;
    }

    /// <summary>Moves the departure only if it is still in <paramref name="fromStatus"/>.</summary>
    public async Task<bool> SetDepartureStatusAsync(ulong departureId, string fromStatus, string toStatus,
        CancellationToken ct)
    {
        await using var command = Command("UPDATE tour_departures SET status = @to WHERE id = @id AND status = @from");
        command.Parameters.AddWithValue("@to", toStatus);
        command.Parameters.AddWithValue("@id", departureId);
        command.Parameters.AddWithValue("@from", fromStatus);
        return await command.ExecuteNonQueryAsync(ct) == 1;
    }

    /// <summary>Orders of a departure still holding seats: unpaid holds and paid, confirmed orders.</summary>
    public async Task<IReadOnlyList<ulong>> ListLiveDepartureBookingsAsync(ulong departureId, CancellationToken ct)
    {
        await using var command = Command("""
            SELECT i.booking_id FROM tour_booking_details td JOIN booking_items i ON i.id = td.booking_item_id
            WHERE td.tour_departure_id = @id AND i.status IN (@pending, @confirmed) ORDER BY i.booking_id
            """);
        command.Parameters.AddWithValue("@id", departureId);
        command.Parameters.AddWithValue("@pending", BookingItemStatus.Pending);
        command.Parameters.AddWithValue("@confirmed", BookingItemStatus.Confirmed);
        return await command.ReadAllAsync(r => r.GetUInt64("booking_id"), ct);
    }

    public async Task<DepartureState?> FindDepartureStateAsync(ulong departureId, CancellationToken ct)
    {
        // Departures of a hidden tour read as missing, like the tour page (404).
        await using var command = Command("""
            SELECT d.status, d.departure_date, d.capacity, d.reserved_seats, d.sales_close_days
            FROM tour_departures d JOIN tours t ON t.id = d.tour_id
            WHERE d.id = @id AND t.status = 'published'
            """);
        command.Parameters.AddWithValue("@id", departureId);
        return await command.ReadSingleAsync(r => new DepartureState(r.GetString("status"),
            r.GetDateOnly("departure_date"), r.GetInt32("capacity"), r.GetInt32("reserved_seats"),
            r.GetInt32("sales_close_days")), ct);
    }

    public async Task<TourPricingRow> GetTourPricingAsync(ulong departureId, CancellationToken ct)
    {
        await using var command = Command("""
            SELECT t.title, t.code, d.operating_branch_id, l.name AS departure_from, d.departure_date,
                d.return_date, d.adult_price, d.child_price, d.infant_price, d.is_non_refundable, d.tour_id
            FROM tour_departures d
            JOIN tours t ON t.id = d.tour_id
            JOIN locations l ON l.id = d.departure_location_id
            WHERE d.id = @id
            """);
        command.Parameters.AddWithValue("@id", departureId);
        return await command.ReadSingleAsync(r => new TourPricingRow(r.GetString("title"), r.GetString("code"),
                r.GetUInt64("operating_branch_id"), r.GetString("departure_from"), r.GetDateOnly("departure_date"),
                r.GetDateOnly("return_date"), r.GetDecimal("adult_price"), r.GetNullableDecimal("child_price"),
                r.GetNullableDecimal("infant_price"), r.GetBoolean("is_non_refundable"), r.GetUInt64("tour_id")), ct)
            ?? throw new InvalidOperationException("Reserved departure disappeared inside the transaction.");
    }

    /// <summary>The tour's program, read in the booking transaction so it matches the moment of the order.</summary>
    public Task<TourProgram> GetTourProgramAsync(ulong tourId, CancellationToken ct) =>
        TourProgramSql.ReadAsync(connection, transaction, tourId, ct);

    /// <summary>Cheapest active VND offer valid for every night of the stay [checkIn, lastNight].</summary>
    public async Task<HotelQuoteRow?> FindHotelQuoteAsync(ulong roomTypeId, DateOnly checkIn, DateOnly lastNight,
        CancellationToken ct)
    {
        await using var command = Command("""
            SELECT r.name AS room_name, h.name AS hotel_name, l.name AS city, r.max_guests,
                o.id AS offer_id, o.nightly_price, o.terms, o.is_non_refundable
            FROM room_types r
            JOIN hotels h ON h.id = r.hotel_id AND h.status = 'active'
            JOIN locations l ON l.id = h.location_id
            LEFT JOIN hotel_offers o ON o.id = (
                SELECT offer.id FROM hotel_offers offer
                WHERE offer.room_type_id = r.id AND offer.status = 'active' AND offer.currency = 'VND'
                  AND offer.valid_from <= @checkIn AND offer.valid_to >= @lastNight
                ORDER BY offer.nightly_price, offer.id LIMIT 1)
            WHERE r.id = @id
            """);
        command.Parameters.AddWithValue("@id", roomTypeId);
        command.Parameters.AddWithValue("@checkIn", checkIn);
        command.Parameters.AddWithValue("@lastNight", lastNight);
        return await command.ReadSingleAsync(r => new HotelQuoteRow(r.GetString("room_name"),
            r.GetString("hotel_name"), r.GetString("city"), r.GetInt32("max_guests"),
            r.IsDBNull(r.GetOrdinal("offer_id")) ? null : r.GetUInt64("offer_id"),
            r.GetNullableDecimal("nightly_price"), r.GetNullableString("terms"),
            !r.IsDBNull(r.GetOrdinal("is_non_refundable")) && r.GetBoolean("is_non_refundable")), ct);
    }

    public async Task<FlightQuoteRow?> FindSellableFlightQuoteAsync(ulong offerId, DateTime nowUtc,
        CancellationToken ct)
    {
        await using var command = Command("""
            SELECT f.id AS flight_id, o.id AS offer_id, f.flight_number, a.name AS airline,
                origin.code AS origin_code, COALESCE(oc.name, origin.name) AS origin_city,
                destination.code AS destination_code, COALESCE(dc.name, destination.name) AS destination_city,
                f.depart_at, f.arrive_at, o.cabin_class, o.quoted_price,
                CONCAT_WS(' ', o.baggage_terms, o.change_cancel_terms) AS terms,
                o.allotment_seats - o.sold_seats AS remaining_seats
            FROM flight_offers o
            JOIN flights f ON f.id = o.flight_id
            JOIN airlines a ON a.id = f.airline_id
            JOIN locations origin ON origin.id = f.origin_location_id
            LEFT JOIN locations oc ON oc.id = origin.parent_id
            JOIN locations destination ON destination.id = f.destination_location_id
            LEFT JOIN locations dc ON dc.id = destination.parent_id
            WHERE o.id = @id AND o.status = 'active' AND o.currency = 'VND'
              AND (o.expires_at IS NULL OR o.expires_at > @now) AND f.depart_at > @now
              AND (o.allotment_seats IS NULL OR o.sold_seats < o.allotment_seats)
            """);
        command.Parameters.AddWithValue("@id", offerId);
        command.Parameters.AddWithValue("@now", nowUtc);
        return await command.ReadSingleAsync(ReadFlightQuote, ct);
    }

    public async Task<ulong> InsertBookingAsync(NewBooking booking, DateOnly today, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await InsertBookingRowAsync(booking, BookingCodeGenerator.Create(today), ct);
            }
            catch (MySqlException ex) when (ex.Number == DuplicateKeyError && attempt < MaxCodeAttempts)
            {
                // Random code collided; MySQL rolls back only the failed statement, so simply retry.
            }
        }
    }

    public async Task<ulong> InsertItemAsync(ulong bookingId, NewBooking booking, CancellationToken ct)
    {
        await using var command = Command("""
            INSERT INTO booking_items (booking_id, service_type, status, quantity, unit_price, total_price,
                price_snapshot)
            VALUES (@bookingId, @type, @status, @quantity, @unitPrice, @total, @snapshot)
            """);
        command.Parameters.AddWithValue("@bookingId", bookingId);
        command.Parameters.AddWithValue("@type", booking.ServiceType);
        command.Parameters.AddWithValue("@status", BookingItemStatus.InitialFor(booking.HoldsSeats));
        command.Parameters.AddWithValue("@quantity", booking.Quote.Quantity);
        command.Parameters.AddWithValue("@unitPrice", booking.Quote.UnitPrice);
        command.Parameters.AddWithValue("@total", booking.Quote.Total);
        command.Parameters.AddWithValue("@snapshot", JsonSerializer.Serialize(booking.Snapshot, SnapshotJson));
        await command.ExecuteNonQueryAsync(ct);
        return (ulong)command.LastInsertedId;
    }

    public async Task InsertTourDetailAsync(ulong itemId, ValidTourRequest tour, CancellationToken ct)
    {
        await using var command = Command("""
            INSERT INTO tour_booking_details (booking_item_id, tour_departure_id, adult_count, child_count,
                infant_count)
            VALUES (@item, @departure, @adults, @children, @infants)
            """);
        command.Parameters.AddWithValue("@item", itemId);
        command.Parameters.AddWithValue("@departure", tour.DepartureId);
        command.Parameters.AddWithValue("@adults", tour.Adults);
        command.Parameters.AddWithValue("@children", tour.Children);
        command.Parameters.AddWithValue("@infants", tour.Infants);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task InsertHotelDetailAsync(ulong itemId, ValidHotelRequest hotel, ulong offerId,
        CancellationToken ct)
    {
        await using var command = Command("""
            INSERT INTO hotel_booking_details (booking_item_id, room_type_id, hotel_offer_id, check_in, check_out,
                room_count, guest_count)
            VALUES (@item, @roomType, @offer, @checkIn, @checkOut, @rooms, @guests)
            """);
        command.Parameters.AddWithValue("@item", itemId);
        command.Parameters.AddWithValue("@roomType", hotel.RoomTypeId);
        command.Parameters.AddWithValue("@offer", offerId);
        command.Parameters.AddWithValue("@checkIn", hotel.CheckIn);
        command.Parameters.AddWithValue("@checkOut", hotel.CheckOut);
        command.Parameters.AddWithValue("@rooms", hotel.Rooms);
        command.Parameters.AddWithValue("@guests", hotel.Guests);
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>
    /// Takes seats from a deal's allotment. The guarded UPDATE is the concurrency control: two customers can never
    /// oversell the last seats. False means fewer than `seats` remain.
    /// </summary>
    public async Task<bool> TryTakeAllotmentSeatsAsync(ulong offerId, int seats, CancellationToken ct)
    {
        await using var command = Command("""
            UPDATE flight_offers SET sold_seats = sold_seats + @seats
            WHERE id = @id AND allotment_seats IS NOT NULL AND sold_seats + @seats <= allotment_seats
            """);
        command.Parameters.AddWithValue("@id", offerId);
        command.Parameters.AddWithValue("@seats", seats);
        return await command.ExecuteNonQueryAsync(ct) == 1;
    }

    public async Task ReleaseAllotmentSeatsAsync(ulong offerId, int seats, CancellationToken ct)
    {
        await using var command = Command("""
            UPDATE flight_offers SET sold_seats = sold_seats - @seats
            WHERE id = @id AND allotment_seats IS NOT NULL AND sold_seats >= @seats
            """);
        command.Parameters.AddWithValue("@id", offerId);
        command.Parameters.AddWithValue("@seats", seats);
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Seats left on a deal right now, for the "only N left" message; null when it is not a deal.</summary>
    public async Task<int?> FindRemainingAllotmentAsync(ulong offerId, CancellationToken ct)
    {
        await using var command = Command("""
            SELECT allotment_seats - sold_seats AS remaining_seats FROM flight_offers WHERE id = @id
            """);
        command.Parameters.AddWithValue("@id", offerId);
        var value = await command.ExecuteScalarAsync(ct);
        return value is null or DBNull ? null : Convert.ToInt32(value);
    }

    public async Task InsertFlightDetailAsync(ulong itemId, FlightQuoteRow quote, CancellationToken ct)
    {
        await using var command = Command("""
            INSERT INTO flight_booking_details (booking_item_id, flight_id, flight_offer_id, cabin_class)
            VALUES (@item, @flight, @offer, @cabin)
            """);
        command.Parameters.AddWithValue("@item", itemId);
        command.Parameters.AddWithValue("@flight", quote.FlightId);
        command.Parameters.AddWithValue("@offer", quote.OfferId);
        command.Parameters.AddWithValue("@cabin", quote.CabinClass);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task InsertPassengersAsync(ulong itemId, IEnumerable<ValidPassenger> passengers, CancellationToken ct)
    {
        await using var command = Command("""
            INSERT INTO booking_passengers (booking_item_id, full_name, passenger_type, birth_date, note)
            VALUES (@item, @name, @type, @birthDate, @note)
            """);
        foreach (var passenger in passengers)
        {
            command.Parameters.Clear();
            command.Parameters.AddWithValue("@item", itemId);
            command.Parameters.AddWithValue("@name", passenger.FullName);
            command.Parameters.AddWithValue("@type", passenger.PassengerType);
            command.Parameters.AddWithValue("@birthDate", passenger.BirthDate);
            command.Parameters.AddWithValue("@note", passenger.Note);
            await command.ExecuteNonQueryAsync(ct);
        }
    }

    /// <summary>
    /// Records the refund against the order's successful payment, in the cancelling transaction. VNPAY refunds stay
    /// pending until staff refund on the VNPAY portal; nothing is sent to VNPAY from here.
    /// </summary>
    /// <param name="policyAmount">What the fee table gives back (migration 028); null when no table applies.</param>
    /// <param name="createdBy">The staff member queueing it; null for the customer's own cancellation.</param>
    /// <summary>
    /// Queues a refund on the order's payments, newest first, never more on one payment than it still holds (a deposit
    /// order paid twice may need both). An order paid once gets one row, as it always did.
    /// </summary>
    public async Task InsertRefundAsync(ulong bookingId, ulong itemId, decimal amount, string reason,
        decimal? policyAmount, ulong? createdBy, CancellationToken ct)
    {
        var rooms = await PaymentRoomsAsync(bookingId, ct);
        // A confirmed tour always has its payment; without one the cancellation must not commit.
        if (rooms.Count == 0)
            throw new InvalidOperationException($"Confirmed booking {bookingId} has no successful payment to refund.");
        var shares = RefundShares(rooms, amount);
        foreach (var (payment, share) in shares)
        {
            // Each row keeps the refund's ratio to the fee table, so the second-person rule reads the same per row.
            var policy = policyAmount is { } p ? (p >= amount ? share : Math.Round(share * p / amount, 0)) : (decimal?)null;
            await InsertRefundRowAsync(payment, itemId, share, reason, policy, createdBy, ct);
        }
    }

    /// <summary>Newest payment first, up to what each still holds; anything left goes on the newest (as before).
    /// </summary>
    private static List<(PaymentRoom Payment, decimal Share)> RefundShares(IReadOnlyList<PaymentRoom> rooms,
        decimal amount)
    {
        var shares = new List<(PaymentRoom, decimal)>();
        var left = amount;
        foreach (var room in rooms.Where(r => r.Room > 0))
        {
            if (left <= 0) break;
            var take = Math.Min(room.Room, left);
            shares.Add((room, take));
            left -= take;
        }
        if (left > 0 && shares.Count == 0) shares.Add((rooms[0], left));
        else if (left > 0) shares[0] = (shares[0].Item1, shares[0].Item2 + left);
        return shares;
    }

    private sealed record PaymentRoom(ulong Id, string Provider, decimal Amount, decimal Room);

    private async Task<IReadOnlyList<PaymentRoom>> PaymentRoomsAsync(ulong bookingId, CancellationToken ct)
    {
        await using var command = Command("""
            SELECT p.id, p.provider, p.amount, p.amount - (SELECT COALESCE(SUM(r.amount), 0) FROM refunds r
                WHERE r.payment_id = p.id AND r.status <> 'failed') AS room
            FROM payments p WHERE p.booking_id = @booking AND p.status = @paid
            ORDER BY p.id DESC FOR UPDATE
            """);
        command.Parameters.AddWithValue("@booking", bookingId);
        command.Parameters.AddWithValue("@paid", PaymentStatus.Succeeded);
        return await command.ReadAllAsync(r => new PaymentRoom(r.GetUInt64("id"), r.GetString("provider"),
            r.GetDecimal("amount"), r.GetDecimal("room")), ct);
    }

    private async Task InsertRefundRowAsync(PaymentRoom payment, ulong itemId, decimal amount, string reason,
        decimal? policyAmount, ulong? createdBy, CancellationToken ct)
    {
        await using var command = Command("""
            INSERT INTO refunds (payment_id, booking_item_id, amount, reason, status, policy_amount, created_by_user_id)
            VALUES (@payment, @item, @amount, @reason, @status, @policy, @createdBy)
            """);
        command.Parameters.AddWithValue("@payment", payment.Id);
        command.Parameters.AddWithValue("@item", itemId);
        command.Parameters.AddWithValue("@amount", amount);
        command.Parameters.AddWithValue("@reason", reason);
        command.Parameters.AddWithValue("@status",
            payment.Provider == PaymentProvider.Simulated ? RefundStatus.Succeeded : RefundStatus.Pending);
        command.Parameters.AddWithValue("@policy", policyAmount);
        command.Parameters.AddWithValue("@createdBy", createdBy);
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>
    /// Money VNPAY collected for an order that was already cancelled: the whole payment is owed back, so it joins
    /// the refund queue as pending (staff refund it on the VNPAY portal).
    /// </summary>
    /// <summary>Queues the full refund of a refund_needed payment (late or duplicate) for staff.</summary>
    public async Task InsertLateRefundAsync(ulong itemId, string idempotencyKey, string reason, CancellationToken ct)
    {
        await using var command = Command("""
            INSERT INTO refunds (payment_id, booking_item_id, amount, reason, status, policy_amount)
            SELECT p.id, @item, p.amount, @reason, @pending, p.amount FROM payments p
            WHERE p.idempotency_key = @key AND p.status = @refundNeeded
            """);
        command.Parameters.AddWithValue("@item", itemId);
        command.Parameters.AddWithValue("@reason", reason);
        command.Parameters.AddWithValue("@pending", RefundStatus.Pending);
        command.Parameters.AddWithValue("@key", idempotencyKey);
        command.Parameters.AddWithValue("@refundNeeded", PaymentStatus.RefundNeeded);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<LockedItem?> LockItemAsync(ulong bookingId, CancellationToken ct)
    {
        await using var command = Command("""
            SELECT b.id AS booking_id, i.id AS item_id, b.customer_id, b.selling_branch_id, i.service_type,
                i.status, td.tour_departure_id, i.quantity, i.price_snapshot, b.hold_expires_at, b.total,
                fd.flight_offer_id, b.payment_due_at, b.subtotal, b.discount_total, b.payment_plan, b.deposit_amount,
                b.balance_due, b.balance_due_at, b.order_value
            FROM bookings b
            JOIN booking_items i ON i.booking_id = b.id
            LEFT JOIN tour_booking_details td ON td.booking_item_id = i.id
            LEFT JOIN flight_booking_details fd ON fd.booking_item_id = i.id
            WHERE b.id = @id
            ORDER BY i.id LIMIT 1
            FOR UPDATE
            """);
        command.Parameters.AddWithValue("@id", bookingId);
        return await command.ReadSingleAsync(ReadLockedItem, ct);
    }

    /// <summary>Sets (or clears) the partner payment deadline; the caller already locked the booking row.</summary>
    public async Task SetPaymentDueAsync(ulong bookingId, DateTime? dueUtc, CancellationToken ct)
    {
        await using var command = Command("UPDATE bookings SET payment_due_at = @due WHERE id = @id");
        command.Parameters.AddWithValue("@due", dueUtc);
        command.Parameters.AddWithValue("@id", bookingId);
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Compare-and-set on the item status; false means another request changed it first.</summary>
    public async Task<bool> TransitionItemAsync(LockedItem item, string toStatus, string? confirmationCode,
        CancellationToken ct)
    {
        await using var command = Command("""
            UPDATE booking_items
            SET status = @to, supplier_confirmation_code = COALESCE(@code, supplier_confirmation_code)
            WHERE id = @item AND status = @from
            """);
        command.Parameters.AddWithValue("@to", toStatus);
        command.Parameters.AddWithValue("@code", confirmationCode);
        command.Parameters.AddWithValue("@item", item.ItemId);
        command.Parameters.AddWithValue("@from", item.Status);
        if (await command.ExecuteNonQueryAsync(ct) != 1) return false;

        command.Parameters.Clear();
        command.CommandText = "UPDATE bookings SET status = @status WHERE id = @booking";
        command.Parameters.AddWithValue("@status", BookingStatus.FromItemStatus(toStatus));
        command.Parameters.AddWithValue("@booking", item.BookingId);
        await command.ExecuteNonQueryAsync(ct);
        return true;
    }

    /// <summary>
    /// Records a succeeded simulated payment. Returns false when the idempotency key was already used, so a
    /// retried request never charges twice.
    /// </summary>
    public async Task<bool> TryInsertPaymentAsync(ulong bookingId, decimal amount, string idempotencyKey,
        DateTime nowUtc, CancellationToken ct, string purpose = PaymentPurpose.Full)
    {
        await using var command = Command("""
            INSERT INTO payments (booking_id, provider, provider_transaction_id, idempotency_key, amount, purpose,
                currency, status, paid_at)
            VALUES (@booking, @provider, @transaction, @key, @amount, @purpose, 'VND', @status, @now)
            """);
        command.Parameters.AddWithValue("@purpose", purpose);
        command.Parameters.AddWithValue("@booking", bookingId);
        command.Parameters.AddWithValue("@provider", PaymentProvider.Simulated);
        var transactionId = PaymentProvider.SimulatedTransactionPrefix + Guid.NewGuid().ToString("N");
        command.Parameters.AddWithValue("@transaction", transactionId);
        command.Parameters.AddWithValue("@key", idempotencyKey);
        command.Parameters.AddWithValue("@amount", amount);
        command.Parameters.AddWithValue("@status", PaymentStatus.Succeeded);
        command.Parameters.AddWithValue("@now", nowUtc);
        try
        {
            await command.ExecuteNonQueryAsync(ct);
            return true;
        }
        catch (MySqlException ex) when (ex.Number == DuplicateKeyError)
        {
            return false;
        }
    }

    public async Task<bool> HasPaymentAsync(ulong bookingId, string idempotencyKey, CancellationToken ct)
    {
        await using var command = Command("""
            SELECT COUNT(*) FROM payments
            WHERE booking_id = @booking AND idempotency_key = @key AND status = @status
            """);
        command.Parameters.AddWithValue("@booking", bookingId);
        command.Parameters.AddWithValue("@key", idempotencyKey);
        command.Parameters.AddWithValue("@status", PaymentStatus.Succeeded);
        return Convert.ToInt64(await command.ExecuteScalarAsync(ct)) > 0;
    }

    /// <summary>
    /// Status of the payment row (any status) for this idempotency key, or null when none exists.
    /// Used for VNPAY idempotency: a failed or refund_needed row also stops re-processing.
    /// </summary>
    public async Task<string?> FindPaymentStatusByKeyAsync(string idempotencyKey, CancellationToken ct)
    {
        await using var command = Command(
            "SELECT status FROM payments WHERE idempotency_key = @key LIMIT 1");
        command.Parameters.AddWithValue("@key", idempotencyKey);
        return await command.ExecuteScalarAsync(ct) as string;
    }

    /// <summary>
    /// Records a VNPAY payment result (succeeded, failed, or refund_needed).
    /// Returns false when idempotency_key already exists (concurrent or duplicate IPN).
    /// Requires migration 011 (gateway_meta column) to have been applied.
    /// </summary>
    public async Task<bool> TryInsertGatewayPaymentAsync(ulong bookingId, decimal amount,
        string idempotencyKey, string providerTransactionId, string status,
        IDictionary<string, string>? gatewayMeta, DateTime nowUtc, CancellationToken ct,
        string provider = PaymentProvider.VnPay, string purpose = PaymentPurpose.Full)
    {
        await using var command = Command("""
            INSERT INTO payments (booking_id, provider, provider_transaction_id, idempotency_key,
                amount, purpose, currency, gateway_meta, status, paid_at)
            VALUES (@booking, @provider, @txnNo, @key, @amount, @purpose, 'VND', @meta, @status, @paidAt)
            """);
        command.Parameters.AddWithValue("@purpose", purpose);
        command.Parameters.AddWithValue("@booking", bookingId);
        command.Parameters.AddWithValue("@provider", provider);
        command.Parameters.AddWithValue("@txnNo", providerTransactionId);
        command.Parameters.AddWithValue("@key", idempotencyKey);
        command.Parameters.AddWithValue("@amount", amount);
        command.Parameters.AddWithValue("@meta",
            gatewayMeta is null ? null : JsonSerializer.Serialize(gatewayMeta, GatewayMetaJson));
        command.Parameters.AddWithValue("@status", status);
        command.Parameters.AddWithValue("@paidAt",
            status == PaymentStatus.Succeeded ? nowUtc : (DateTime?)null);
        try
        {
            await command.ExecuteNonQueryAsync(ct);
            return true;
        }
        catch (MySqlException ex) when (ex.Number == DuplicateKeyError)
        {
            return false;
        }
    }

    private static readonly JsonSerializerOptions GatewayMetaJson =
        new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    /// <summary>Back-office changes log themselves in the same transaction (audit_logs, migration 015).</summary>
    public Task WriteAuditAsync(AuditEntry entry, CancellationToken ct) =>
        AuditLogWriter.WriteAsync(connection, transaction, entry, ct);

    public Task CommitAsync(CancellationToken ct) => transaction.CommitAsync(ct);

    public async ValueTask DisposeAsync()
    {
        await transaction.DisposeAsync();
        await connection.DisposeAsync();
    }

    private async Task<ulong> InsertBookingRowAsync(NewBooking booking, string code, CancellationToken ct)
    {
        await using var command = Command("""
            INSERT INTO bookings (booking_code, customer_id, selling_branch_id, contact_name, contact_phone,
                contact_email, invoice_company_name, invoice_tax_code, invoice_address, invoice_email, status,
                currency, subtotal, discount_total, total, hold_expires_at, payment_plan, deposit_amount)
            VALUES (@code, @customer, @branch, @contactName, @contactPhone, @contactEmail, @invoiceName,
                @invoiceTaxCode, @invoiceAddress, @invoiceEmail, @status, 'VND', @subtotal, @discount, @total,
                @holdExpiresAt, @plan, @deposit)
            """);
        command.Parameters.AddWithValue("@code", code);
        command.Parameters.AddWithValue("@customer", booking.CustomerId);
        command.Parameters.AddWithValue("@branch", booking.SellingBranchId);
        command.Parameters.AddWithValue("@contactName", booking.Contact?.FullName);
        command.Parameters.AddWithValue("@contactPhone", booking.Contact?.Phone);
        command.Parameters.AddWithValue("@contactEmail", booking.Contact?.Email);
        command.Parameters.AddWithValue("@invoiceName", booking.Invoice?.CompanyName);
        command.Parameters.AddWithValue("@invoiceTaxCode", booking.Invoice?.TaxCode);
        command.Parameters.AddWithValue("@invoiceAddress", booking.Invoice?.Address);
        command.Parameters.AddWithValue("@invoiceEmail", booking.Invoice?.Email);
        command.Parameters.AddWithValue("@status", BookingStatus.Pending);
        command.Parameters.AddWithValue("@subtotal", booking.Quote.Total);
        command.Parameters.AddWithValue("@discount", booking.Discount);
        command.Parameters.AddWithValue("@total", booking.Quote.AfterDiscount(booking.Discount));
        command.Parameters.AddWithValue("@holdExpiresAt", booking.HoldExpiresAt);
        command.Parameters.AddWithValue("@plan", booking.PaymentPlan);
        command.Parameters.AddWithValue("@deposit", booking.DepositAmount);
        await command.ExecuteNonQueryAsync(ct);
        return (ulong)command.LastInsertedId;
    }

    private MySqlCommand Command(string sql) => new(sql, connection, transaction);

    private static FlightQuoteRow ReadFlightQuote(MySqlDataReader r) => new(
        r.GetUInt64("flight_id"), r.GetUInt64("offer_id"), r.GetString("flight_number"), r.GetString("airline"),
        r.GetString("origin_code"), r.GetString("origin_city"), r.GetString("destination_code"),
        r.GetString("destination_city"), r.GetUtcDateTime("depart_at"), r.GetUtcDateTime("arrive_at"),
        r.GetString("cabin_class"), r.GetDecimal("quoted_price"), r.GetNullableString("terms"),
        r.GetNullableInt("remaining_seats"));

    private static LockedItem ReadLockedItem(MySqlDataReader r)
    {
        var snapshot = BookingSnapshotReader.Read(r.GetNullableString("price_snapshot"));
        return new LockedItem(r.GetUInt64("booking_id"), r.GetUInt64("item_id"), r.GetUInt64("customer_id"),
            r.IsDBNull(r.GetOrdinal("selling_branch_id")) ? null : r.GetUInt64("selling_branch_id"),
            r.GetString("service_type"), r.GetString("status"),
            r.IsDBNull(r.GetOrdinal("tour_departure_id")) ? null : r.GetUInt64("tour_departure_id"),
            r.GetInt32("quantity"), snapshot?.StartDate, snapshot?.EndDate,
            r.GetNullableUtcDateTime("hold_expires_at"), r.GetDecimal("total"),
            r.IsDBNull(r.GetOrdinal("flight_offer_id")) ? null : r.GetUInt64("flight_offer_id"),
            snapshot?.NonRefundable ?? false, r.GetNullableUtcDateTime("payment_due_at"), snapshot,
            r.GetDecimal("subtotal"), r.GetDecimal("discount_total"), r.GetString("payment_plan"),
            r.GetNullableDecimal("deposit_amount"), r.GetDecimal("balance_due"),
            r.GetNullableUtcDateTime("balance_due_at"), r.GetNullableDecimal("order_value"));
    }
}

public static class BookingSnapshotReader
{
    public static BookingSnapshot? Read(string? json) => string.IsNullOrEmpty(json)
        ? null
        : JsonSerializer.Deserialize<BookingSnapshot>(json, BookingWriteSession.SnapshotJson);
}
