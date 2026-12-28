using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Configuration;

using TravelHub.Api.Features.Promotions;
using TravelHub.Api.Features.RevenueManagement;

namespace TravelHub.Api.Features.Bookings;

/// <summary>
/// Customer-side ordering. Tours hold real seats until a server-computed deadline; hotels and flights only
/// request a partner quote.
/// </summary>
/// <param name="revenue">Null where a test builds the service by hand: seats are then never sold by class.</param>
public sealed class BookingService(BookingRepository repository, VietnamClock clock, IOptions<BookingOptions> options,
    IOptions<SePayOptions> sePay, BookingEmailNotifier emails, ILogger<BookingService> logger,
    IOptions<RevenueManagementOptions>? revenue = null)
{
    public async Task<BookingDetailDto> CreateTourAsync(ulong customerId, CreateTourBookingRequest request,
        CancellationToken ct)
    {
        var tour = BookingRequestValidator.Tour(request);
        var contact = BookingRequestValidator.Contact(request.Contact);
        var invoice = BookingInvoiceRules.Validate(request.Invoice);
        var today = clock.Today;
        ulong bookingId;
        await using (var session = await repository.BeginWriteAsync(ct))
        {
            var seats = tour.Adults + tour.Children;
            // The class is chosen under the departure's row lock, then the seats are taken in the same transaction.
            var fare = await TourFares.ChooseAsync(session, revenue?.Value, tour.DepartureId, seats, today, true, ct);
            if (!await session.TryReserveSeatsAsync(tour.DepartureId, seats, today, ct))
                throw await ExplainReservationFailureAsync(session, tour.DepartureId, seats, today, ct);
            var pricing = TourFares.Apply(await session.GetTourPricingAsync(tour.DepartureId, ct), fare);
            // Throws 400 and rolls the seat reservation back with the transaction.
            var (quote, promo) = await PriceTourAsync(session, pricing, tour, request.PromotionCode, customerId, ct);
            TourFares.EnsureExpected(request.FareClass, fare, pricing, quote, revenue?.Value);
            var program = await session.GetTourProgramAsync(pricing.TourId, ct);
            var discount = promo?.Discount ?? 0;
            // Throws 400 (rolling the seats back) when a deposit is asked for but not allowed.
            var plan = DepositRules.Plan(request.PaymentPlan, options.Value.Deposit, ServiceType.Tour,
                pricing.DepartureDate, today, pricing.NonRefundable);
            var deposit = plan == PaymentPlan.Deposit
                ? DepositRules.Amount(quote.AfterDiscount(discount), options.Value.Deposit) : (decimal?)null;
            var booking = new NewBooking(customerId, pricing.OperatingBranchId, ServiceType.Tour, quote,
                BookingSnapshots.Tour(pricing, quote, options.Value.TourHold, program, options.Value.Deposit),
                clock.UtcNow + options.Value.TourHold,
                contact, discount, invoice, plan, deposit);
            bookingId = await session.InsertBookingAsync(booking, today, ct);
            if (fare is not null) await session.SetFareClassAsync(bookingId, fare.Code, ct);
            await PromotionApplier.RedeemAsync(session, promo, bookingId, customerId, ct);
            var itemId = await session.InsertItemAsync(bookingId, booking, ct);
            await session.InsertTourDetailAsync(itemId, tour, ct);
            await session.InsertPassengersAsync(itemId, tour.Passengers, ct);
            await session.CommitAsync(ct);
        }
        logger.LogInformation("Tour booking {BookingId} created, departure {DepartureId}", bookingId, tour.DepartureId);
        await emails.SendHoldCreatedAsync(bookingId, ct);
        return await GetForCustomerAsync(customerId, bookingId, ct);
    }

    /// <summary>
    /// The price the order would get now, from the very steps <see cref="CreateTourAsync"/> runs. Read-only: the
    /// transaction is never committed, so no seat is held and the promotion use is not taken.
    /// </summary>
    public async Task<TourQuoteDto> QuoteTourAsync(ulong customerId, TourQuoteRequest request, CancellationToken ct)
    {
        var tour = BookingRequestValidator.TourQuote(request);
        var today = clock.Today;
        await using var session = await repository.BeginWriteAsync(ct);
        var state = await session.FindDepartureStateAsync(tour.DepartureId, ct);
        var seats = tour.Adults + tour.Children;
        if (state is null || !state.IsOnSale(today)
            || state.Capacity - state.ReservedSeats < seats)
            throw await ExplainReservationFailureAsync(session, tour.DepartureId, seats, today, ct);
        var fare = await TourFares.ChooseAsync(session, revenue?.Value, tour.DepartureId, seats, today, false, ct);
        var pricing = TourFares.Apply(await session.GetTourPricingAsync(tour.DepartureId, ct), fare);
        var (quote, promo) = await PriceTourAsync(session, pricing, tour, request.PromotionCode, customerId, ct);
        var discount = promo?.Discount ?? 0;
        var total = quote.AfterDiscount(discount);
        var deposit = options.Value.Deposit;
        return new TourQuoteDto(quote.Lines, quote.Total, discount, total, state.Capacity - state.ReservedSeats,
            DepositRules.Offer(deposit, total, pricing.DepartureDate, today, pricing.NonRefundable),
            DepositRules.Refusal(deposit, ServiceType.Tour, pricing.DepartureDate, today, pricing.NonRefundable),
            TourFares.Describe(fare, revenue?.Value, pricing.DepartureDate));
    }

    /// <summary>Infant fare check, price lines and mã giảm giá: shared by the order and its quote.</summary>
    private async Task<(PriceQuote Quote, AppliedPromotion? Promotion)> PriceTourAsync(BookingWriteSession session,
        TourPricingRow pricing, ValidTourRequest tour, string? promotionCode, ulong customerId, CancellationToken ct)
    {
        BookingRequestValidator.TourInfants(tour, pricing.InfantPrice, pricing.DepartureDate, clock.Today);
        var quote = BookingPricing.ForTour(pricing.AdultPrice, pricing.ChildPrice, tour.Adults, tour.Children,
            pricing.InfantPrice, tour.Infants);
        var promo = await PromotionApplier.CheckAsync(session, promotionCode, customerId, ServiceType.Tour,
            pricing.TourId, quote.Total, clock.UtcNow, ct);
        return (quote, promo);
    }

    public async Task<BookingDetailDto> CreateHotelAsync(ulong customerId, CreateHotelBookingRequest request,
        CancellationToken ct)
    {
        var today = clock.Today;
        var hotel = BookingRequestValidator.Hotel(request, today);
        var contact = BookingRequestValidator.Contact(request.Contact);
        var invoice = BookingInvoiceRules.Validate(request.Invoice);
        ulong bookingId;
        await using (var session = await repository.BeginWriteAsync(ct))
        {
            var quoteRow = await session.FindHotelQuoteAsync(hotel.RoomTypeId, hotel.CheckIn,
                    hotel.CheckOut.AddDays(-1), ct)
                ?? throw ApiException.NotFound("Loại phòng không tồn tại hoặc khách sạn đã ngừng hợp tác.");
            if (hotel.Guests > quoteRow.MaxGuests * hotel.Rooms)
                throw ApiException.BadRequest($"Mỗi phòng tối đa {quoteRow.MaxGuests} khách. Vui lòng thêm phòng.");
            if (quoteRow is not { OfferId: { } offerId, NightlyPrice: { } nightly })
                throw ApiException.Conflict("Đối tác chưa có giá cho toàn bộ khoảng ngày này. Vui lòng chọn ngày khác.");
            var quote = BookingPricing.ForHotel(nightly, BookingPricing.Nights(hotel.CheckIn, hotel.CheckOut),
                hotel.Rooms);
            var promo = await PromotionApplier.CheckAsync(session, request.PromotionCode, customerId,
                ServiceType.Hotel, null, quote.Total, clock.UtcNow, ct);
            var booking = new NewBooking(customerId, null, ServiceType.Hotel, quote,
                BookingSnapshots.Hotel(quoteRow, hotel, quote), Contact: contact, Discount: promo?.Discount ?? 0,
                Invoice: invoice);
            bookingId = await session.InsertBookingAsync(booking, today, ct);
            await PromotionApplier.RedeemAsync(session, promo, bookingId, customerId, ct);
            var itemId = await session.InsertItemAsync(bookingId, booking, ct);
            await session.InsertHotelDetailAsync(itemId, hotel, offerId, ct);
            await session.InsertPassengersAsync(itemId,
                [new ValidPassenger(hotel.LeadGuestName, PassengerType.Adult, null)], ct);
            await session.CommitAsync(ct);
        }
        logger.LogInformation("Hotel booking {BookingId} sent to partner, room type {RoomTypeId}",
            bookingId, hotel.RoomTypeId);
        return await GetForCustomerAsync(customerId, bookingId, ct);
    }

    public async Task<BookingDetailDto> CreateFlightAsync(ulong customerId, CreateFlightBookingRequest request,
        CancellationToken ct)
    {
        var flight = BookingRequestValidator.Flight(request);
        var contact = BookingRequestValidator.Contact(request.Contact);
        var invoice = BookingInvoiceRules.Validate(request.Invoice);
        ulong bookingId;
        await using (var session = await repository.BeginWriteAsync(ct))
        {
            var quoteRow = await session.FindSellableFlightQuoteAsync(flight.OfferId, clock.UtcNow, ct)
                ?? throw ApiException.Conflict("Báo giá chuyến bay đã hết hạn hoặc không còn bán. Vui lòng tìm lại.");
            var quote = BookingPricing.ForFlight(quoteRow.Price, flight.Passengers.Count);
            if (quoteRow.IsDeal) await TakeAllotmentSeatsAsync(session, quoteRow.OfferId, quote.Quantity, ct);
            // Only a deal gets a hold deadline; that deadline is what marks the order as holding allotment seats.
            DateTime? holdUntil = quoteRow.IsDeal ? clock.UtcNow + options.Value.DealHold : null;
            var promo = await PromotionApplier.CheckAsync(session, request.PromotionCode, customerId,
                ServiceType.Flight, null, quote.Total, clock.UtcNow, ct);
            var booking = new NewBooking(customerId, null, ServiceType.Flight, quote,
                BookingSnapshots.Flight(quoteRow, quote), holdUntil, contact, promo?.Discount ?? 0, invoice);
            bookingId = await session.InsertBookingAsync(booking, clock.Today, ct);
            await PromotionApplier.RedeemAsync(session, promo, bookingId, customerId, ct);
            var itemId = await session.InsertItemAsync(bookingId, booking, ct);
            await session.InsertFlightDetailAsync(itemId, quoteRow, ct);
            await session.InsertPassengersAsync(itemId, flight.Passengers, ct);
            await session.CommitAsync(ct);
        }
        logger.LogInformation("Flight booking {BookingId} created, offer {OfferId}", bookingId, flight.OfferId);
        return await GetForCustomerAsync(customerId, bookingId, ct);
    }

    /// <summary>Sets, changes or (all fields empty) withdraws the company invoice details until issued.</summary>
    public async Task<BookingDetailDto> UpdateInvoiceAsync(ulong customerId, string rawId, BookingInvoiceInput input,
        CancellationToken ct)
    {
        var bookingId = ResourceId.Parse(rawId, "id");
        var invoice = BookingInvoiceRules.Validate(input);
        if (!await repository.UpdateInvoiceAsync(bookingId, customerId, invoice, ct))
        {
            // Reading through the owner check also hides other customers' orders (404).
            var current = await GetForCustomerAsync(customerId, bookingId, ct);
            if (current.Invoice?.IssuedAt is not null)
                throw ApiException.Conflict(
                    "Hóa đơn đã được xuất, không sửa được thông tin nữa. Vui lòng liên hệ tổng đài.");
        }
        return await GetForCustomerAsync(customerId, bookingId, ct);
    }

    public Task<IReadOnlyList<BookingSummaryDto>> ListForCustomerAsync(ulong customerId, CancellationToken ct) =>
        repository.ListForCustomerAsync(customerId, ct);

    public Task<BookingDetailDto> GetForCustomerAsync(ulong customerId, string rawId, CancellationToken ct) =>
        GetForCustomerAsync(customerId, ResourceId.Parse(rawId, "id"), ct);

    /// <summary>Problem "code" when the refund shown to the customer no longer matches (e.g. a day passed).</summary>
    public const string CancellationQuoteChangedCode = "cancellation_quote_changed";

    /// <summary>
    /// Unpaid orders are withdrawn for free. A paid tour is cancelled against the fee table: seats go back and the
    /// refund is recorded in the same transaction, but only if it still equals what the customer was shown.
    /// </summary>
    public async Task<BookingDetailDto> CancelForCustomerAsync(ulong customerId, string rawId,
        CancelBookingRequest request, CancellationToken ct)
    {
        var bookingId = ResourceId.Parse(rawId, "id");
        var today = clock.Today;
        decimal? refund = null;
        await using (var session = await repository.BeginWriteAsync(ct))
        {
            var item = await session.LockItemAsync(bookingId, ct);
            // Someone else's order is reported as missing so order ids cannot be probed.
            if (item is null || item.CustomerId != customerId) throw NotFound();
            if (!BookingLifecycle.CustomerCanCancel(item.Status, item.StartDate, today))
                refund = await RefundPaidAsync(session, item, request, today, ct);
            await BookingLifecycle.CloseAsync(session, item, BookingItemStatus.Cancelled, ct);
            await session.CommitAsync(ct);
        }
        logger.LogInformation("Booking {BookingId} cancelled by customer", bookingId);
        await emails.SendCancelledAsync(bookingId, refund, null, ct);
        return await GetForCustomerAsync(customerId, bookingId, ct);
    }

    /// <returns>The refund owed to the customer (0 for a "giá ưu đãi" order or a trip too close).</returns>
    private async Task<decimal> RefundPaidAsync(BookingWriteSession session, LockedItem item,
        CancelBookingRequest request, DateOnly today, CancellationToken ct)
    {
        if (!BookingLifecycle.CustomerCanCancelPaid(item.ServiceType, item.Status, item.StartDate, today))
            throw ApiException.Conflict(
                "Đơn này không tự hủy được trên website. Vui lòng liên hệ tổng đài để được hỗ trợ.");
        var value = item.SettlementValue;
        var quote = Quote(value, CancellationPolicy.PaidTowardOrder(value, item.BalanceDue), item.StartDate!.Value,
            today, item.NonRefundable);
        if (request.ExpectedRefund != quote.RefundAmount)
            throw new ApiException(StatusCodes.Status409Conflict,
                "Số tiền hoàn đã thay đổi. Vui lòng tải lại đơn để xem mức phí mới trước khi hủy.",
                CancellationQuoteChangedCode);
        if (quote.RefundAmount > 0)
            await session.InsertRefundAsync(item.BookingId, item.ItemId, quote.RefundAmount,
                CancellationPolicy.RefundReason(quote), quote.RefundAmount, null, ct);
        logger.LogInformation("Paid booking {BookingId} cancelled {Days} days ahead, fee {Percent}%", item.BookingId,
            quote.DaysBeforeDeparture, quote.FeePercent);
        return quote.RefundAmount;
    }

    /// <summary>The one quote for the screen and the refund: fee on the order value, refund from what was paid.
    /// </summary>
    private CancellationQuoteDto Quote(decimal total, decimal paid, DateOnly departure, DateOnly today,
        bool nonRefundable) =>
        CancellationPolicy.Quote(total, paid, departure, today, nonRefundable, options.Value.EffectiveCancellationTiers);

    private async Task<BookingDetailDto> GetForCustomerAsync(ulong customerId, ulong bookingId, CancellationToken ct)
    {
        var row = await repository.FindDetailAsync(bookingId, ct);
        if (row is null || row.CustomerId != customerId) throw NotFound();
        var summary = row.Summary;
        var today = clock.Today;
        var paidCancel = BookingLifecycle.CustomerCanCancelPaid(summary.ServiceType, summary.ItemStatus,
            summary.StartDate, today);
        var canCancel = paidCancel || BookingLifecycle.CustomerCanCancel(summary.ItemStatus, summary.StartDate, today);
        var holdsSeats = BookingLifecycle.HoldsSeats(summary.ServiceType, summary.HoldExpiresAt);
        var canPay = BookingLifecycle.CanPay(holdsSeats, summary.ItemStatus, summary.HoldExpiresAt, clock.UtcNow,
            summary.PaymentDueAt);
        var balance = summary.Payment?.BalanceDue ?? 0;
        var value = CancellationPolicy.SettlementValue(summary.Total, summary.Payment?.OrderValue);
        var quote = paidCancel
            ? Quote(value, CancellationPolicy.PaidTowardOrder(value, balance), summary.StartDate!.Value, today,
                row.Snapshot?.NonRefundable ?? false)
            : null;
        var canPayBalance = DepositRules.CanPayBalance(summary.ItemStatus, balance, summary.Payment?.BalanceDueAt,
            clock.UtcNow);
        var due = canPay || canPayBalance ? DepositRules.AmountDue(summary.ItemStatus,
            summary.Payment?.Plan ?? PaymentPlan.Full, summary.Payment?.DepositAmount, summary.Total, balance) : null;
        return BookingMapper.ToDetail(row, canCancel, canPay, includeCustomer: false, quote, clock.UtcNow) with
        {
            HoldMinutes = holdsSeats ? options.Value.HoldMinutesFor(summary.ServiceType) : null,
            CanPaySimulated = (canPay || canPayBalance) && options.Value.SimulatedPaymentEnabled,
            // SePay takes full payments only, and only when the merchant keys are set (else the button is hidden).
            CanPaySePay = canPay && !canPayBalance && summary.Payment?.Plan != PaymentPlan.Deposit
                && sePay.Value.IsConfigured,
            CanPayBalance = canPayBalance,
            AmountDueNow = due?.Amount,
        };
    }

    /// <summary>Takes deal seats or explains, with the live count, why there are not enough left.</summary>
    private static async Task TakeAllotmentSeatsAsync(BookingWriteSession session, ulong offerId, int seats,
        CancellationToken ct)
    {
        if (await session.TryTakeAllotmentSeatsAsync(offerId, seats, ct)) return;
        var remaining = await session.FindRemainingAllotmentAsync(offerId, ct) ?? 0;
        throw ApiException.Conflict(remaining > 0
            ? $"Chỉ còn {remaining} ghế giá này, không đủ cho {seats} hành khách."
            : "Vé giá này vừa hết ghế. Vui lòng chọn chuyến khác.");
    }

    private static async Task<ApiException> ExplainReservationFailureAsync(BookingWriteSession session,
        ulong departureId, int seats, DateOnly today, CancellationToken ct)
    {
        var state = await session.FindDepartureStateAsync(departureId, ct);
        if (state is null) return ApiException.NotFound("Lịch khởi hành không tồn tại.");
        if (!state.IsOnSale(today))
            return ApiException.Conflict("Lịch khởi hành này đã đóng nhận khách.");
        var left = Math.Max(0, state.Capacity - state.ReservedSeats);
        return ApiException.Conflict(left == 0
            ? "Lịch khởi hành đã hết chỗ."
            : $"Lịch khởi hành chỉ còn {left} chỗ, không đủ cho {seats} khách.");
    }

    private static ApiException NotFound() => ApiException.NotFound("Không tìm thấy đơn đặt chỗ.");
}
