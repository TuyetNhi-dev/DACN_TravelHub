using System.Text;
using Microsoft.Extensions.Options;
using MySqlConnector;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.RevenueManagement;

namespace TravelHub.Api.Features.Bookings;

public sealed record BookingDetailRow(BookingSummaryDto Summary, decimal Subtotal, decimal DiscountTotal,
    ulong CustomerId, ulong? SellingBranchId, string? ConfirmationCode, DateTime? PaidAt,
    BookingSnapshot? Snapshot, IReadOnlyList<PassengerDto> Passengers, BookingContactDto? Contact = null,
    BookingInvoiceDto? Invoice = null, string? TourId = null, TourProgramDto? Program = null,
    IReadOnlyList<BookingChangeDto>? Changes = null, IReadOnlyList<PaymentRecordDto>? Payments = null,
    string? FareClassName = null);

/// <param name="Query">Exact booking code, or part of the customer's name, email or phone.</param>
/// <param name="CustomerId">Only this customer's orders (the admin customer profile).</param>
/// <param name="Balance">Deposit orders by deadline (BalanceFilter): due within 3 days, or overdue; null = all.
/// </param>
public sealed record StaffBookingFilter(string? ItemStatus, string? ServiceType, ScopeSet Scope,
    DateTime? FromUtc = null, DateTime? ToUtc = null, ulong? BranchId = null, string? Query = null,
    ulong? CustomerId = null, bool InvoicePending = false, string? Balance = null, DateTime? NowUtc = null);

/// <summary>The "Đã thu / Còn nợ" filters of the admin order list.</summary>
public static class BalanceFilter
{
    public const string DueSoon = "due_soon";
    public const string Overdue = "overdue";
    public const int DueSoonDays = 3;

    public static readonly IReadOnlySet<string> All = new HashSet<string> { DueSoon, Overdue };
}

/// <param name="revenue">Names the fare class on a tour order; null where a test builds the repository by hand
/// (the default class names then apply).</param>
public sealed class BookingRepository(MySqlConnectionFactory connections,
    IOptions<RevenueManagementOptions>? revenue = null)
{
    private static readonly RevenueManagementOptions DefaultRevenue = new();

    private const int MaxCustomerOrders = 100;

    // Each order has exactly one item in this version; the subquery keeps the join one row per order.
    private const string SummarySelect = """
        SELECT b.id, b.booking_code, b.status, b.subtotal, b.discount_total, b.total, b.created_at,
            b.customer_id, b.selling_branch_id, b.hold_expires_at, b.payment_due_at,
            (SELECT MAX(p.paid_at) FROM payments p WHERE p.booking_id = b.id AND p.status = 'succeeded') AS paid_at,
            b.payment_plan, b.deposit_amount, b.balance_due, b.balance_due_at, b.order_value,
            (SELECT COALESCE(SUM(p.amount), 0) FROM payments p WHERE p.booking_id = b.id AND p.status = 'succeeded')
            - (SELECT COALESCE(SUM(r.amount), 0) FROM refunds r JOIN payments p ON p.id = r.payment_id
               WHERE p.booking_id = b.id AND p.status = 'succeeded' AND r.status <> 'failed') AS amount_paid,
            i.id AS item_id, i.service_type, i.status AS item_status, i.supplier_confirmation_code, i.price_snapshot,
            u.full_name, u.email, u.phone, b.contact_name, b.contact_phone, b.contact_email,
            b.invoice_company_name, b.invoice_tax_code, b.invoice_address, b.invoice_email, b.invoice_number,
            b.invoice_issued_at,
            (SELECT d.tour_id FROM tour_booking_details td JOIN tour_departures d ON d.id = td.tour_departure_id
             WHERE td.booking_item_id = i.id) AS tour_id,
            (SELECT d.status FROM tour_booking_details td JOIN tour_departures d ON d.id = td.tour_departure_id
             WHERE td.booking_item_id = i.id) AS departure_status
        FROM bookings b
        JOIN booking_items i ON i.id = (SELECT MIN(x.id) FROM booking_items x WHERE x.booking_id = b.id)
        JOIN users u ON u.id = b.customer_id
        """;

    public async Task<BookingWriteSession> BeginWriteAsync(CancellationToken ct)
    {
        var connection = await connections.OpenAsync(ct);
        try
        {
            var transaction = await connection.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
            return new BookingWriteSession(connection, transaction);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    public async Task<IReadOnlyList<BookingSummaryDto>> ListForCustomerAsync(ulong customerId, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand(SummarySelect
            + " WHERE b.customer_id = @customer ORDER BY b.created_at DESC, b.id DESC LIMIT " + MaxCustomerOrders,
            connection);
        command.Parameters.AddWithValue("@customer", customerId);
        return await command.ReadAllAsync(reader => ReadSummary(reader, includeCustomer: false), ct);
    }

    /// <summary>Orders sold by a branch of the scope (global also sees orders without a branch), newest first.</summary>
    public async Task<IReadOnlyList<BookingSummaryDto>> ListForStaffAsync(StaffBookingFilter filter,
        CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        var sql = new StringBuilder(SummarySelect).Append(" WHERE 1 = 1");
        ScopeSql.AppendBranchFilter(sql, command, "b.selling_branch_id", filter.Scope);
        if (filter.ItemStatus is not null)
        {
            sql.Append(" AND i.status = @itemStatus");
            command.Parameters.AddWithValue("@itemStatus", filter.ItemStatus);
        }
        if (filter.ServiceType is not null)
        {
            sql.Append(" AND i.service_type = @serviceType");
            command.Parameters.AddWithValue("@serviceType", filter.ServiceType);
        }
        SqlFilter.AddIfPresent(sql, command, "b.created_at >= @from", "@from", filter.FromUtc);
        SqlFilter.AddIfPresent(sql, command, "b.created_at < @to", "@to", filter.ToUtc);
        SqlFilter.AddIfPresent(sql, command, "b.selling_branch_id = @branchId", "@branchId", filter.BranchId);
        SqlFilter.AddIfPresent(sql, command, "b.customer_id = @customerId", "@customerId", filter.CustomerId);
        // Paid orders whose company invoice is still to be issued (the "Chờ xuất hóa đơn" filter).
        if (filter.InvoicePending)
            sql.Append(" AND b.invoice_tax_code IS NOT NULL AND b.invoice_issued_at IS NULL")
                .Append($" AND i.status IN ('{BookingItemStatus.Confirmed}', '{BookingItemStatus.Completed}')");
        if (filter.Balance is not null && filter.NowUtc is { } now)
        {
            // Overdue lasts until the hold-expiry sweep (seconds) cancels the order: it mostly shows a stuck job.
            sql.Append(filter.Balance == BalanceFilter.Overdue
                ? " AND b.balance_due > 0 AND b.balance_due_at <= @balanceNow"
                : " AND b.balance_due > 0 AND b.balance_due_at > @balanceNow"
                  + $" AND b.balance_due_at <= @balanceNow + INTERVAL {BalanceFilter.DueSoonDays} DAY");
            command.Parameters.AddWithValue("@balanceNow", now);
        }
        if (filter.Query is not null)
        {
            sql.Append(" AND (b.booking_code = @code OR u.full_name LIKE @like OR u.email LIKE @like"
                + " OR u.phone LIKE @like OR b.contact_name LIKE @like OR b.contact_phone LIKE @like"
                + " OR b.contact_email LIKE @like)");
            command.Parameters.AddWithValue("@code", filter.Query.ToUpperInvariant());
            command.Parameters.AddWithValue("@like", SqlText.Contains(filter.Query));
        }
        sql.Append(" ORDER BY b.created_at DESC, b.id DESC LIMIT ").Append(BookingLimits.MaxStaffListSize);
        command.CommandText = sql.ToString();
        return await command.ReadAllAsync(reader => ReadSummary(reader, includeCustomer: true), ct);
    }

    public async Task<BookingDetailRow?> FindDetailAsync(ulong bookingId, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand(SummarySelect + " WHERE b.id = @id", connection);
        command.Parameters.AddWithValue("@id", bookingId);
        var row = await command.ReadSingleAsync(ReadDetail, ct);
        if (row is null) return null;
        return row with
        {
            Passengers = await ListPassengersAsync(connection, bookingId, ct),
            Program = await ProgramAsync(connection, row, ct),
            Changes = await ListChangesAsync(connection, bookingId, ct),
            Payments = await ListPaymentsAsync(connection, bookingId, ct),
            FareClassName = await FareClassNameAsync(connection, row, bookingId, ct),
        };
    }

    /// <summary>The fare class a tour order bought; every order before migration 033 is the standard class.</summary>
    private async Task<string?> FareClassNameAsync(MySqlConnection connection, BookingDetailRow row, ulong bookingId,
        CancellationToken ct)
    {
        if (row.Summary.ServiceType != ServiceType.Tour) return null;
        await using var command = new MySqlCommand("SELECT fare_class FROM bookings WHERE id = @id", connection);
        command.Parameters.AddWithValue("@id", bookingId);
        var code = await command.ExecuteScalarAsync(ct) as string ?? FareClassCodes.Standard;
        return (revenue?.Value ?? DefaultRevenue).NameOf(code);
    }

    private static async Task<IReadOnlyList<PaymentRecordDto>> ListPaymentsAsync(MySqlConnection connection,
        ulong bookingId, CancellationToken ct)
    {
        await using var command = new MySqlCommand("""
            SELECT id, provider, purpose, amount, status, paid_at, created_at FROM payments
            WHERE booking_id = @id ORDER BY created_at, id
            """, connection);
        command.Parameters.AddWithValue("@id", bookingId);
        return await command.ReadAllAsync(r => new PaymentRecordDto(r.GetId("id"), r.GetString("provider"),
            r.GetString("purpose"), r.GetDecimal("amount"), r.GetString("status"), r.GetNullableUtcDateTime("paid_at"),
            r.GetUtcDateTime("created_at")), ct);
    }

    /// <summary>
    /// The program frozen into a tour order; an order placed before plan-biz-6 (6a) reads the tour's current
    /// program instead, marked IsCurrent.
    /// </summary>
    private static async Task<TourProgramDto?> ProgramAsync(MySqlConnection connection, BookingDetailRow row,
        CancellationToken ct)
    {
        if (row.Summary.ServiceType != ServiceType.Tour) return null;
        if (row.Snapshot?.Program is { } saved) return TourProgramDto.For(saved, null);
        return row.TourId is { } tourId
            ? TourProgramDto.For(null, await TourProgramSql.ReadAsync(connection, null, ResourceId.Parse(tourId, "id"),
                ct))
            : null;
    }

    /// <summary>Looks up the internal booking ID from the human-readable booking_code.</summary>
    public async Task<ulong?> FindIdByCodeAsync(string code, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand(
            "SELECT id FROM bookings WHERE booking_code = @code", connection);
        command.Parameters.AddWithValue("@code", code);
        var result = await command.ExecuteScalarAsync(ct);
        return result is null or DBNull ? null : Convert.ToUInt64(result);
    }

    /// <summary>Unpaid seat holds (tours and flight deals) whose deadline has passed, oldest first.</summary>
    public async Task<IReadOnlyList<ulong>> ListExpiredHoldsAsync(DateTime nowUtc, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT b.id FROM bookings b JOIN booking_items i ON i.booking_id = b.id
            WHERE b.hold_expires_at <= @now AND i.status = @pending
            ORDER BY b.hold_expires_at, b.id LIMIT @limit
            """, connection);
        command.Parameters.AddWithValue("@now", nowUtc);
        command.Parameters.AddWithValue("@pending", BookingItemStatus.Pending);
        command.Parameters.AddWithValue("@limit", BookingLimits.ExpiredHoldBatchSize);
        return await command.ReadAllAsync(reader => reader.GetUInt64("id"), ct);
    }

    /// <summary>Partner orders confirmed by staff whose payment window has closed, oldest deadline first.</summary>
    public async Task<IReadOnlyList<ulong>> ListOverduePaymentsAsync(DateTime nowUtc, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT b.id FROM bookings b JOIN booking_items i ON i.booking_id = b.id
            WHERE b.payment_due_at <= @now AND i.status = @awaitingPayment
            ORDER BY b.payment_due_at, b.id LIMIT @limit
            """, connection);
        command.Parameters.AddWithValue("@now", nowUtc);
        command.Parameters.AddWithValue("@awaitingPayment", BookingItemStatus.AwaitingPayment);
        command.Parameters.AddWithValue("@limit", BookingLimits.ExpiredHoldBatchSize);
        return await command.ReadAllAsync(reader => reader.GetUInt64("id"), ct);
    }

    /// <summary>Confirmed deposit orders still owing after their balance deadline, oldest deadline first.</summary>
    public Task<IReadOnlyList<ulong>> ListOverdueBalancesAsync(DateTime nowUtc, CancellationToken ct) =>
        ListBalanceAsync("b.balance_due_at <= @now", nowUtc, 0, ct);

    /// <summary>Deposit orders owing, not reminded yet, whose deadline is within the reminder window (the due day and
    /// the <paramref name="reminderDays"/> days before it), deadline not passed.</summary>
    public Task<IReadOnlyList<ulong>> ListBalanceRemindersDueAsync(DateTime nowUtc, int reminderDays,
        CancellationToken ct) =>
        ListBalanceAsync("b.balance_reminder_sent_at IS NULL AND b.balance_due_at > @now"
            + " AND b.balance_due_at <= @now + INTERVAL (@days + 1) DAY", nowUtc, reminderDays, ct);

    private async Task<IReadOnlyList<ulong>> ListBalanceAsync(string condition, DateTime nowUtc, int days,
        CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand($"""
            SELECT b.id FROM bookings b JOIN booking_items i ON i.booking_id = b.id
            WHERE b.balance_due > 0 AND i.status = @confirmed AND {condition}
            ORDER BY b.balance_due_at, b.id LIMIT @limit
            """, connection);
        command.Parameters.AddWithValue("@now", nowUtc);
        command.Parameters.AddWithValue("@days", days);
        command.Parameters.AddWithValue("@confirmed", BookingItemStatus.Confirmed);
        command.Parameters.AddWithValue("@limit", BookingLimits.ExpiredHoldBatchSize);
        return await command.ReadAllAsync(reader => reader.GetUInt64("id"), ct);
    }

    private static async Task<IReadOnlyList<PassengerDto>> ListPassengersAsync(MySqlConnection connection,
        ulong bookingId, CancellationToken ct)
    {
        await using var command = new MySqlCommand("""
            SELECT p.id, p.full_name, p.passenger_type, p.birth_date, p.note
            FROM booking_passengers p JOIN booking_items i ON i.id = p.booking_item_id
            WHERE i.booking_id = @id AND p.cancelled_at IS NULL ORDER BY p.id
            """, connection);
        command.Parameters.AddWithValue("@id", bookingId);
        return await command.ReadAllAsync(r => new PassengerDto(r.GetString("full_name"),
            r.GetString("passenger_type"), r.GetNullableDateOnly("birth_date"), r.GetNullableString("note"),
            r.GetId("id")), ct);
    }

    /// <summary>Changes made to the order after booking (booking_changes, migration 029), oldest first.</summary>
    private static async Task<IReadOnlyList<BookingChangeDto>> ListChangesAsync(MySqlConnection connection,
        ulong bookingId, CancellationToken ct)
    {
        await using var command = new MySqlCommand("""
            SELECT created_at, change_type, summary, amount_delta FROM booking_changes
            WHERE booking_id = @id ORDER BY created_at, id
            """, connection);
        command.Parameters.AddWithValue("@id", bookingId);
        return await command.ReadAllAsync(r => new BookingChangeDto(r.GetUtcDateTime("created_at"),
            r.GetString("change_type"), r.GetString("summary"), r.GetDecimal("amount_delta")), ct);
    }

    private static BookingSummaryDto ReadSummary(MySqlDataReader reader, bool includeCustomer)
    {
        var snapshot = BookingSnapshotReader.Read(reader.GetNullableString("price_snapshot"));
        var customer = includeCustomer
            ? new BookingCustomerDto(reader.GetId("customer_id"), reader.GetString("full_name"),
                reader.GetString("email"), reader.GetNullableString("phone"))
            : null;
        return new BookingSummaryDto(reader.GetId("id"), reader.GetString("booking_code"),
            reader.GetString("service_type"), reader.GetString("status"), reader.GetString("item_status"),
            snapshot?.Title ?? reader.GetString("booking_code"), snapshot?.Subtitle, snapshot?.StartDate,
            reader.GetDecimal("total"), reader.GetUtcDateTime("created_at"),
            reader.GetNullableUtcDateTime("hold_expires_at"), customer, reader.GetNullableString("departure_status"),
            reader.GetNullableUtcDateTime("payment_due_at"), new BookingPaymentDto(reader.GetString("payment_plan"),
                reader.GetNullableDecimal("deposit_amount"), reader.GetDecimal("amount_paid"),
                reader.GetDecimal("balance_due"), reader.GetNullableUtcDateTime("balance_due_at"),
                reader.GetNullableDecimal("order_value")));
    }

    /// <summary>
    /// The customer sets, changes or (null) withdraws the invoice details; refused once staff issued the invoice.
    /// False when nothing changed: not this customer's order, or already issued (the caller tells which).
    /// </summary>
    public async Task<bool> UpdateInvoiceAsync(ulong bookingId, ulong customerId, BookingInvoiceDto? invoice,
        CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            UPDATE bookings SET invoice_company_name = @name, invoice_tax_code = @taxCode, invoice_address = @address,
                invoice_email = @email
            WHERE id = @id AND customer_id = @customer AND invoice_issued_at IS NULL
            """, connection);
        command.Parameters.AddWithValue("@name", invoice?.CompanyName);
        command.Parameters.AddWithValue("@taxCode", invoice?.TaxCode);
        command.Parameters.AddWithValue("@address", invoice?.Address);
        command.Parameters.AddWithValue("@email", invoice?.Email);
        command.Parameters.AddWithValue("@id", bookingId);
        command.Parameters.AddWithValue("@customer", customerId);
        return await command.ExecuteNonQueryAsync(ct) == 1;
    }

    /// <summary>
    /// Staff record the issued invoice: only on a paid order that asked for one and has none yet. The audit row is
    /// written in the same transaction.
    /// </summary>
    public Task<bool> IssueInvoiceAsync(ulong bookingId, string invoiceNumber, AuditEntry audit,
        CancellationToken ct) =>
        connections.InTransactionAsync(async tx =>
        {
            var rows = await tx.ExecuteAsync("""
                UPDATE bookings b SET b.invoice_number = @number, b.invoice_issued_at = UTC_TIMESTAMP(6)
                WHERE b.id = @id AND b.invoice_tax_code IS NOT NULL AND b.invoice_issued_at IS NULL
                  AND EXISTS (SELECT 1 FROM booking_items i WHERE i.booking_id = b.id
                              AND i.status IN (@confirmed, @completed))
                """, ct, ("@number", invoiceNumber), ("@id", bookingId),
                ("@confirmed", BookingItemStatus.Confirmed), ("@completed", BookingItemStatus.Completed));
            if (rows == 1) await AuditLogWriter.WriteAsync(tx.Connection, tx.Inner, audit, ct);
            return rows == 1;
        }, ct);

    private static BookingDetailRow ReadDetail(MySqlDataReader reader) => new(
        ReadSummary(reader, includeCustomer: true),
        reader.GetDecimal("subtotal"),
        reader.GetDecimal("discount_total"),
        reader.GetUInt64("customer_id"),
        reader.IsDBNull(reader.GetOrdinal("selling_branch_id")) ? null : reader.GetUInt64("selling_branch_id"),
        reader.GetNullableString("supplier_confirmation_code"),
        reader.GetNullableUtcDateTime("paid_at"),
        BookingSnapshotReader.Read(reader.GetNullableString("price_snapshot")),
        [],
        ReadContact(reader),
        BookingInvoiceRules.Read(reader),
        reader.GetNullableId("tour_id"));

    private static BookingContactDto? ReadContact(MySqlDataReader reader) =>
        reader.GetNullableString("contact_name") is { } name
            ? new BookingContactDto(name, reader.GetString("contact_phone"), reader.GetNullableString("contact_email"))
            : null;
}
