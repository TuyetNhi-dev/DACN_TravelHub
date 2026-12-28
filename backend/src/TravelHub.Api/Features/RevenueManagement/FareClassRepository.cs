using System.Globalization;
using System.Text;
using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Forecast;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.RevenueManagement;

/// <summary>What the nightly plan needs about one departure on sale that has classes.</summary>
public sealed record PlanInput(ulong DepartureId, DateOnly DepartureDate, int SeatsLeft, DemandOutlook? Outlook,
    IReadOnlyList<DepartureFareClass> Classes, IReadOnlyDictionary<string, int> Sold);

/// <summary>A departure on sale that has classes, within an operator's scope.</summary>
public sealed record ClassedDeparture(ulong Id, string TourCode, DateOnly DepartureDate, int Capacity,
    int ReservedSeats, decimal AdultPrice)
{
    public int SeatsLeft => Math.Max(0, Capacity - ReservedSeats);
}

/// <summary>departure_fare_classes for the nightly plan and the pages; booking reads them in its transaction.</summary>
public sealed class FareClassRepository(MySqlConnectionFactory connections)
{
    public async Task<Dictionary<ulong, IReadOnlyList<DepartureFareClass>>> ListAsync(
        IReadOnlyCollection<ulong> departureIds, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        return await FareClassSql.ReadAsync(connection, null, departureIds, ct);
    }

    /// <summary>Gives every departure on sale without classes the configured ones (non-refundable departures keep
    /// their single price). Returns how many departures got classes.</summary>
    public async Task<int> EnsureClassesAsync(IReadOnlyList<FareClassOption> classes, DateOnly today,
        CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var find = new MySqlCommand($"""
            SELECT d.id FROM tour_departures d
            WHERE {DepartureSales.OnSaleSql} AND d.is_non_refundable = 0
              AND NOT EXISTS (SELECT 1 FROM departure_fare_classes f WHERE f.departure_id = d.id)
            """, connection);
        find.Parameters.AddWithValue("@today", today);
        var missing = await find.ReadAllAsync(r => r.GetUInt64("id"), ct);
        if (missing.Count == 0 || classes.Count == 0) return 0;
        await using var transaction = await connection.BeginTransactionAsync(ct);
        foreach (var batch in missing.Chunk(100))
        {
            await using var insert = new MySqlCommand { Connection = connection, Transaction = transaction };
            for (var k = 0; k < classes.Count; k++)
            {
                insert.Parameters.AddWithValue($"@c{k}", classes[k].Code);
                insert.Parameters.AddWithValue($"@r{k}", Math.Round((decimal)classes[k].PriceRatio, 4));
                insert.Parameters.AddWithValue($"@u{k}", classes[k].SalesUntilDays);
            }
            for (var i = 0; i < batch.Length; i++) insert.Parameters.AddWithValue($"@d{i}", batch[i]);
            var values = batch.SelectMany((_, i) => classes.Select((_, k) => string.Create(CultureInfo.InvariantCulture,
                $"(@d{i}, @c{k}, {k}, @r{k}, @u{k})")));
            insert.CommandText = "INSERT IGNORE INTO departure_fare_classes (departure_id, fare_class, class_rank, "
                + "price_ratio, sales_until_days) VALUES " + string.Join(", ", values);
            await insert.ExecuteNonQueryAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return missing.Count;
    }

    /// <summary>Departures on sale with classes, their latest forecast and the seats each class holds (unpaid holds
    /// and paid orders, as reserved_seats counts them).</summary>
    public async Task<IReadOnlyList<PlanInput>> PlanInputsAsync(DateOnly today, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand($"""
            SELECT d.id, d.departure_date, d.capacity - d.reserved_seats AS seats_left,
                COALESCE(f.demand, f.predicted) AS demand, COALESCE(f.demand_low, f.low) AS demand_low,
                COALESCE(f.demand_high, f.high) AS demand_high
            FROM tour_departures d {ForecastSql.LatestJoin}
            WHERE {DepartureSales.OnSaleSql}
              AND EXISTS (SELECT 1 FROM departure_fare_classes c WHERE c.departure_id = d.id)
            """, connection);
        command.Parameters.AddWithValue("@today", today);
        var rows = await command.ReadAllAsync(r => (Id: r.GetUInt64("id"), Date: r.GetDateOnly("departure_date"),
            SeatsLeft: Convert.ToInt32(r.GetValue(r.GetOrdinal("seats_left"))), Outlook: Outlook(r)), ct);
        var ids = rows.Select(r => r.Id).ToList();
        var classes = await FareClassSql.ReadAsync(connection, null, ids, ct);
        var sold = await SoldAsync(connection, ids, ct);
        return rows.Select(r => new PlanInput(r.Id, r.Date, r.SeatsLeft, r.Outlook, classes[r.Id],
            sold.GetValueOrDefault(r.Id) ?? new Dictionary<string, int>())).ToList();
    }

    public async Task SavePlansAsync(IReadOnlyList<(ulong DepartureId, ClassPlan Plan)> plans, DateTime computedAt,
        CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var command = new MySqlCommand("""
            UPDATE departure_fare_classes SET protection_level = @level, forecast_demand = @demand, computed_at = @at
            WHERE departure_id = @id AND fare_class = @code
            """, connection, transaction);
        var level = command.Parameters.Add("@level", MySqlDbType.Int32);
        var demand = command.Parameters.Add("@demand", MySqlDbType.Decimal);
        var id = command.Parameters.Add("@id", MySqlDbType.UInt64);
        var code = command.Parameters.Add("@code", MySqlDbType.VarChar);
        command.Parameters.AddWithValue("@at", computedAt);
        foreach (var (departureId, plan) in plans)
        {
            level.Value = plan.ProtectionLevel;
            demand.Value = plan.ForecastDemand is { } value ? (decimal)value : DBNull.Value;
            id.Value = departureId;
            code.Value = plan.Code;
            await command.ExecuteNonQueryAsync(ct);
        }
        await transaction.CommitAsync(ct);
    }

    /// <summary>Seats each class of each departure holds now (unpaid holds and paid orders).</summary>
    public async Task<Dictionary<ulong, IReadOnlyDictionary<string, int>>> SoldAsync(
        IReadOnlyCollection<ulong> departureIds, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        return await SoldAsync(connection, departureIds, ct);
    }

    /// <summary>Departures on sale with classes run by a branch of <paramref name="scope"/>, leaving by
    /// <paramref name="until"/> (null = any date), soonest first.</summary>
    public async Task<IReadOnlyList<ClassedDeparture>> OnSaleAsync(ScopeSet scope, DateOnly today, DateOnly? until,
        CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        var sql = new StringBuilder($"""
            SELECT d.id, t.code, d.departure_date, d.capacity, d.reserved_seats, d.adult_price
            FROM tour_departures d JOIN tours t ON t.id = d.tour_id
            WHERE {DepartureSales.OnSaleSql} AND (@until IS NULL OR d.departure_date <= @until)
              AND EXISTS (SELECT 1 FROM departure_fare_classes c WHERE c.departure_id = d.id)
            """);
        ScopeSql.AppendBranchFilter(sql, command, "d.operating_branch_id", scope);
        command.CommandText = sql.Append(" ORDER BY d.departure_date, d.id").ToString();
        command.Parameters.AddWithValue("@today", today);
        command.Parameters.AddWithValue("@until", until);
        return await command.ReadAllAsync(r => new ClassedDeparture(r.GetUInt64("id"), r.GetString("code"),
            r.GetDateOnly("departure_date"), r.GetInt32("capacity"), r.GetInt32("reserved_seats"),
            r.GetDecimal("adult_price")), ct);
    }

    /// <summary>Net tour revenue per fare class in [start, end): the dashboard's definition (succeeded payments
    /// paid in the period less succeeded refunds made in it), by the selling branch.</summary>
    public async Task<IReadOnlyDictionary<string, decimal>> RevenueByClassAsync(ScopeSet scope, DateTime start,
        DateTime end, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        var sql = new StringBuilder("""
            SELECT b.fare_class, SUM(m.amount) AS revenue
            FROM (
                SELECT p.booking_id, p.amount FROM payments p
                WHERE p.status = 'succeeded' AND p.paid_at >= @start AND p.paid_at < @end
                UNION ALL
                SELECT p.booking_id, -rf.amount FROM refunds rf JOIN payments p ON p.id = rf.payment_id
                WHERE rf.status = 'succeeded' AND p.status = 'succeeded'
                    AND rf.created_at >= @start AND rf.created_at < @end
            ) m
            JOIN bookings b ON b.id = m.booking_id
            WHERE EXISTS (SELECT 1 FROM booking_items i WHERE i.booking_id = b.id AND i.service_type = @tour)
            """);
        ScopeSql.AppendBranchFilter(sql, command, "b.selling_branch_id", scope);
        command.CommandText = sql.Append(" GROUP BY b.fare_class").ToString();
        command.Parameters.AddWithValue("@start", start);
        command.Parameters.AddWithValue("@end", end);
        command.Parameters.AddWithValue("@tour", ServiceType.Tour);
        var rows = await command.ReadAllAsync(r => (r.GetString("fare_class"), r.GetDecimal("revenue")), ct);
        return rows.ToDictionary(row => row.Item1, row => row.Item2);
    }

    /// <summary>The unconstrained demand: EMSR-b needs what people would book, not what the seats allow (forecasts
    /// from before migration 034 fall back to the capped value).</summary>
    private static DemandOutlook? Outlook(MySqlDataReader r) =>
        r.GetNullableDecimal("demand") is { } demand && r.GetNullableInt("demand_low") is { } low
            && r.GetNullableInt("demand_high") is { } high
            ? new DemandOutlook((double)demand, low, high) : null;

    private static async Task<Dictionary<ulong, IReadOnlyDictionary<string, int>>> SoldAsync(
        MySqlConnection connection, IReadOnlyCollection<ulong> departureIds, CancellationToken ct)
    {
        if (departureIds.Count == 0) return [];
        await using var command = new MySqlCommand { Connection = connection };
        var names = departureIds.Select((id, i) =>
        {
            command.Parameters.AddWithValue($"@d{i}", id);
            return $"@d{i}";
        }).ToList();
        command.CommandText = $"""
            SELECT td.tour_departure_id, b.fare_class, SUM(td.adult_count + td.child_count) AS seats
            FROM tour_booking_details td
            JOIN booking_items i ON i.id = td.booking_item_id AND i.status IN (@pending, @confirmed)
            JOIN bookings b ON b.id = i.booking_id
            WHERE td.tour_departure_id IN ({string.Join(", ", names)})
            GROUP BY td.tour_departure_id, b.fare_class
            """;
        command.Parameters.AddWithValue("@pending", BookingItemStatus.Pending);
        command.Parameters.AddWithValue("@confirmed", BookingItemStatus.Confirmed);
        var rows = await command.ReadAllAsync(r => (r.GetUInt64("tour_departure_id"), r.GetString("fare_class"),
            Convert.ToInt32(r.GetValue(r.GetOrdinal("seats")))), ct);
        return rows.GroupBy(r => r.Item1).ToDictionary(g => g.Key,
            g => (IReadOnlyDictionary<string, int>)g.ToDictionary(r => r.Item2, r => r.Item3));
    }
}
