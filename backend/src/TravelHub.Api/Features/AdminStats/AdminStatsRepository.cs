using System.Text;
using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.AdminStats;

/// <summary>What one query filters on: the operator's branches, the service, and a UTC window.</summary>
public sealed record StatsFilter(ScopeSet Scope, string? ServiceType, DateTime StartUtc, DateTime EndUtc);

/// <summary>
/// Read-only figures for /admin/thong-ke, every one summed or counted in MySQL (no rows pulled back to add up).
/// Orders and money follow the selling branch (bookings.selling_branch_id, as the dashboard); departures the
/// operating branch. Nothing here selects a customer's name, phone or email.
/// </summary>
public sealed class AdminStatsRepository(MySqlConnectionFactory connections)
{
    private const string VietnamOffset = "+07:00";
    private const string PaymentsFrom = """
        FROM payments p
        JOIN bookings b ON b.id = p.booking_id
        JOIN booking_items i ON i.booking_id = b.id
        WHERE p.status = @succeeded AND p.paid_at >= @start AND p.paid_at < @end
        """;
    // A refund counts against revenue only when its payment was counted: money returned for a late or duplicate
    // payment (refund_needed) was never revenue.
    private const string RefundsFrom = """
        FROM refunds r
        JOIN payments p ON p.id = r.payment_id
        JOIN bookings b ON b.id = p.booking_id
        JOIN booking_items i ON i.booking_id = b.id
        WHERE r.status = @succeeded AND p.status = @succeeded AND r.created_at >= @start AND r.created_at < @end
        """;
    private const string OrdersFrom = """
        FROM bookings b
        JOIN booking_items i ON i.booking_id = b.id
        WHERE b.created_at >= @start AND b.created_at < @end
        """;

    /// <summary>Balances still owed by confirmed deposit orders of the scope (and service), whenever booked.</summary>
    public async Task<OutstandingTotalsDto> OutstandingAsync(ScopeSet scope, string? serviceType, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        var sql = new StringBuilder("""
            SELECT COUNT(*) AS orders, COALESCE(SUM(b.balance_due), 0) AS amount
            FROM bookings b JOIN booking_items i ON i.booking_id = b.id
            WHERE b.balance_due > 0 AND i.status = @confirmed
            """);
        ScopeSql.AppendBranchFilter(sql, command, "b.selling_branch_id", scope);
        SqlFilter.AddIfPresent(sql, command, "i.service_type = @serviceType", "@serviceType", serviceType);
        command.CommandText = sql.ToString();
        command.Parameters.AddWithValue("@confirmed", BookingItemStatus.Confirmed);
        return (await command.ReadAllAsync(r => new OutstandingTotalsDto(Convert.ToInt32(r.GetValue(0)),
            r.GetDecimal("amount")), ct)).Single();
    }

    public Task<decimal> CollectedAsync(StatsFilter filter, CancellationToken ct) =>
        SumAsync("SELECT COALESCE(SUM(p.amount), 0) " + PaymentsFrom, filter, ct);

    public Task<decimal> RefundedAsync(StatsFilter filter, CancellationToken ct) =>
        SumAsync("SELECT COALESCE(SUM(r.amount), 0) " + RefundsFrom, filter, ct);

    /// <summary>Collected money per Vietnamese day or month, keyed as <paramref name="format"/> gives.</summary>
    public Task<IReadOnlyDictionary<string, decimal>> CollectedByBucketAsync(StatsFilter filter, string format,
        CancellationToken ct) =>
        BucketsAsync("p.paid_at", "SUM(p.amount)", PaymentsFrom, filter, format, ct);

    public Task<IReadOnlyDictionary<string, decimal>> RefundedByBucketAsync(StatsFilter filter, string format,
        CancellationToken ct) =>
        BucketsAsync("r.created_at", "SUM(r.amount)", RefundsFrom, filter, format, ct);

    public async Task<IReadOnlyList<AmountByKeyDto>> CollectedByProviderAsync(StatsFilter filter,
        CancellationToken ct)
    {
        await using var query = await OpenAsync("SELECT p.provider AS k, SUM(p.amount) AS amount "
            + PaymentsFrom, filter, ct);
        query.Command.CommandText = query.Sql.Append(" GROUP BY p.provider ORDER BY amount DESC").ToString();
        return await query.Command.ReadAllAsync(r => new AmountByKeyDto(r.GetString("k"), r.GetDecimal("amount")), ct);
    }

    /// <summary>Orders created in the period: how many, confirmed (or completed) and cancelled.</summary>
    public async Task<OrderTotals> OrderTotalsAsync(StatsFilter filter, CancellationToken ct)
    {
        await using var query = await OpenAsync("""
            SELECT COUNT(*) AS orders,
                COALESCE(SUM(i.status IN (@confirmed, @completed)), 0) AS confirmed,
                COALESCE(SUM(i.status = @cancelled), 0) AS cancelled
            """ + " " + OrdersFrom, filter, ct);
        query.Command.CommandText = query.Sql.ToString();
        StatusParameters(query.Command);
        // An aggregate without GROUP BY always returns exactly one row.
        var counts = (await query.Command.ReadAllAsync(r => (Convert.ToInt32(r.GetValue(0)),
            Convert.ToInt32(r.GetValue(1)), Convert.ToInt32(r.GetValue(2))), ct)).Single();
        var (paid, paidTotal) = await PaidOrdersAsync(filter, ct);
        return new OrderTotals(counts.Item1, counts.Item2, counts.Item3, paid, paidTotal);
    }

    public async Task<IReadOnlyList<CountByKeyDto>> OrdersByStatusAsync(StatsFilter filter, CancellationToken ct)
    {
        await using var query = await OpenAsync("SELECT i.status AS k, COUNT(*) AS n " + OrdersFrom,
            filter, ct);
        query.Command.CommandText = query.Sql.Append(" GROUP BY i.status ORDER BY n DESC").ToString();
        return await query.Command.ReadAllAsync(
            r => new CountByKeyDto(r.GetString("k"), Convert.ToInt32(r.GetValue(1))), ct);
    }

    /// <summary>Tours by money collected in the period, with the travellers of those orders.</summary>
    public async Task<IReadOnlyList<TopTourDto>> TopToursAsync(StatsFilter filter, int limit, CancellationToken ct)
    {
        await using var query = await OpenAsync("""
            SELECT t.id AS tour_id, t.code, t.title, SUM(p.amount) AS revenue,
                SUM(td.adult_count + td.child_count + td.infant_count) AS guests
            FROM payments p
            JOIN bookings b ON b.id = p.booking_id
            JOIN booking_items i ON i.booking_id = b.id
            JOIN tour_booking_details td ON td.booking_item_id = i.id
            JOIN tour_departures d ON d.id = td.tour_departure_id
            JOIN tours t ON t.id = d.tour_id
            WHERE p.status = @succeeded AND p.paid_at >= @start AND p.paid_at < @end
            """, filter with { ServiceType = null }, ct);
        query.Command.CommandText = query.Sql.Append(" GROUP BY t.id, t.code, t.title")
            .Append(" ORDER BY revenue DESC, guests DESC LIMIT @limit").ToString();
        query.Command.Parameters.AddWithValue("@limit", limit);
        return await query.Command.ReadAllAsync(r => new TopTourDto(r.GetId("tour_id"), r.GetString("code"),
            r.GetString("title"), r.GetDecimal("revenue"), Convert.ToInt32(r.GetValue(4))), ct);
    }

    /// <summary>Open departures from today to <paramref name="until"/> under the fill threshold.</summary>
    public async Task<IReadOnlyList<LowFillDepartureDto>> LowFillDeparturesAsync(ScopeSet scope, DateOnly today,
        DateOnly until, int lowFillPercent, int limit, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        var sql = new StringBuilder("""
            SELECT d.id, t.id AS tour_id, t.code, t.title, d.departure_date, br.name AS branch_name,
                d.reserved_seats, d.capacity
            FROM tour_departures d
            JOIN tours t ON t.id = d.tour_id
            LEFT JOIN branches br ON br.id = d.operating_branch_id
            WHERE d.status IN (@open, @guaranteed) AND d.departure_date >= @today AND d.departure_date <= @until
                AND d.capacity > 0
                AND d.reserved_seats * 100 < d.capacity * @lowFill
            """);
        ScopeSql.AppendBranchFilter(sql, command, "d.operating_branch_id", scope);
        command.CommandText = sql.Append(" ORDER BY d.departure_date, d.reserved_seats LIMIT @limit").ToString();
        command.Parameters.AddWithValue("@open", DepartureStatus.Open);
        command.Parameters.AddWithValue("@guaranteed", DepartureStatus.Guaranteed);
        command.Parameters.AddWithValue("@today", today);
        command.Parameters.AddWithValue("@until", until);
        command.Parameters.AddWithValue("@lowFill", lowFillPercent);
        command.Parameters.AddWithValue("@limit", limit);
        return await command.ReadAllAsync(r =>
        {
            var reserved = r.GetInt32("reserved_seats");
            var capacity = r.GetInt32("capacity");
            return new LowFillDepartureDto(r.GetId("id"), r.GetId("tour_id"), r.GetString("code"),
                r.GetString("title"), r.GetDateOnly("departure_date"), r.GetNullableString("branch_name"), reserved,
                capacity, AdminStatsRules.Share(reserved, capacity) ?? 0);
        }, ct);
    }

    private async Task<(int Count, decimal Total)> PaidOrdersAsync(StatsFilter filter, CancellationToken ct)
    {
        await using var query = await OpenAsync("""
            SELECT COUNT(*) AS n, COALESCE(SUM(b.total), 0) AS total
            FROM bookings b
            JOIN booking_items i ON i.booking_id = b.id
            WHERE EXISTS (SELECT 1 FROM payments p WHERE p.booking_id = b.id AND p.status = @succeeded
                AND p.paid_at >= @start AND p.paid_at < @end)
            """, filter, ct);
        query.Command.CommandText = query.Sql.ToString();
        return (await query.Command.ReadAllAsync(r => (Convert.ToInt32(r.GetValue(0)), r.GetDecimal("total")), ct))
            .Single();
    }

    private async Task<decimal> SumAsync(string select, StatsFilter filter, CancellationToken ct)
    {
        await using var query = await OpenAsync(select, filter, ct);
        query.Command.CommandText = query.Sql.ToString();
        return Convert.ToDecimal(await query.Command.ExecuteScalarAsync(ct));
    }

    private async Task<IReadOnlyDictionary<string, decimal>> BucketsAsync(string dateColumn, string sum, string from,
        StatsFilter filter, string format, CancellationToken ct)
    {
        // dateColumn and sum are written in this class, never user input; the format is a parameter.
        await using var query = await OpenAsync(
            $"SELECT DATE_FORMAT(CONVERT_TZ({dateColumn}, '+00:00', @offset), @format) AS bucket, {sum} AS amount "
            + from, filter, ct);
        query.Command.CommandText = query.Sql.Append(" GROUP BY bucket").ToString();
        query.Command.Parameters.AddWithValue("@offset", VietnamOffset);
        query.Command.Parameters.AddWithValue("@format", format);
        var rows = await query.Command.ReadAllAsync(r => (r.GetString("bucket"), r.GetDecimal("amount")), ct);
        return rows.ToDictionary(row => row.Item1, row => row.Item2);
    }

    /// <summary>The query start plus the filters every money and order figure shares.</summary>
    private async Task<OpenQuery> OpenAsync(string select, StatsFilter filter, CancellationToken ct)
    {
        var connection = await connections.OpenAsync(ct);
        var command = new MySqlCommand { Connection = connection };
        var sql = new StringBuilder(select);
        ScopeSql.AppendBranchFilter(sql, command, "b.selling_branch_id", filter.Scope);
        if (filter.ServiceType is not null)
        {
            sql.Append(" AND i.service_type = @serviceType");
            command.Parameters.AddWithValue("@serviceType", filter.ServiceType);
        }
        command.Parameters.AddWithValue("@succeeded", PaymentStatus.Succeeded);
        command.Parameters.AddWithValue("@start", filter.StartUtc);
        command.Parameters.AddWithValue("@end", filter.EndUtc);
        return new OpenQuery(connection, command, sql);
    }

    /// <summary>A connection, its command and the SQL being built; disposing it closes both.</summary>
    private sealed record OpenQuery(MySqlConnection Connection, MySqlCommand Command, StringBuilder Sql)
        : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await Command.DisposeAsync();
            await Connection.DisposeAsync();
        }
    }

    private static void StatusParameters(MySqlCommand command)
    {
        command.Parameters.AddWithValue("@confirmed", BookingItemStatus.Confirmed);
        command.Parameters.AddWithValue("@completed", BookingItemStatus.Completed);
        command.Parameters.AddWithValue("@cancelled", BookingItemStatus.Cancelled);
    }
}
