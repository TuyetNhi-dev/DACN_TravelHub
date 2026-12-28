using System.Globalization;
using System.Text;
using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Forecast;

/// <summary>Writing and reading departure_forecasts.</summary>
public sealed partial class ForecastRepository
{
    private const int InsertBatch = 200;

    /// <summary>All results of one run in one transaction (with its audit line when an admin asked for it).</summary>
    public async Task SaveAsync(IReadOnlyList<(ulong DepartureId, ForecastResult Result)> results, DateTime computedAt,
        bool simulated, AuditEntry? audit, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        foreach (var batch in results.Chunk(InsertBatch))
        {
            await using var command = new MySqlCommand { Connection = connection, Transaction = transaction };
            var values = batch.Select((row, i) => Values(command, i, row.DepartureId, row.Result));
            command.CommandText = "INSERT INTO departure_forecasts (departure_id, computed_at, method, predicted, low,"
                + " high, demand, demand_low, demand_high, risk, risk_probability, paid_now, days_before, basis,"
                + " trained_on_simulated) VALUES "
                + string.Join(", ", values);
            command.Parameters.AddWithValue("@at", computedAt);
            command.Parameters.AddWithValue("@simulated", simulated);
            await command.ExecuteNonQueryAsync(ct);
        }
        if (audit is not null) await AuditLogWriter.WriteAsync(connection, transaction, audit, ct);
        await transaction.CommitAsync(ct);
    }

    private static string Values(MySqlCommand command, int i, ulong departureId, ForecastResult r)
    {
        void Add(string name, object? value) => command.Parameters.AddWithValue($"@{name}{i}", value ?? DBNull.Value);
        Add("d", departureId);
        Add("m", r.Method);
        Add("p", r.Predicted is { } p ? Math.Round((decimal)p, 2) : null);
        Add("lo", r.Low);
        Add("hi", r.High);
        Add("dm", r.Demand is { } demand ? Math.Round((decimal)demand, 2) : null);
        Add("dl", r.DemandLow);
        Add("dh", r.DemandHigh);
        Add("r", r.Risk);
        Add("q", r.RiskProbability is { } q ? Math.Round((decimal)q, 4) : null);
        Add("n", r.PaidNow);
        Add("db", r.DaysBefore);
        Add("b", r.Basis);
        return string.Create(CultureInfo.InvariantCulture,
                $"(@d{i}, @at, @m{i}, @p{i}, @lo{i}, @hi{i}, @dm{i}, @dl{i}, @dh{i}, ")
            + string.Create(CultureInfo.InvariantCulture, $"@r{i}, @q{i}, @n{i}, @db{i}, @b{i}, @simulated)");
    }

    public async Task<DateTime?> LatestComputedAtAsync(CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("SELECT MAX(computed_at) FROM departure_forecasts", connection);
        return await command.ExecuteScalarAsync(ct) is DateTime at ? DateTime.SpecifyKind(at, DateTimeKind.Utc) : null;
    }

    /// <summary>Departures leaving within <paramref name="days"/> whose latest forecast is high or medium risk,
    /// most likely short first; only branches of <paramref name="scope"/>.</summary>
    public async Task<IReadOnlyList<ForecastedDeparture>> AtRiskAsync(ScopeSet scope, DateOnly today, int days,
        CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        var sql = new StringBuilder($"""
            SELECT d.id, t.code, d.departure_date, d.min_guests, d.capacity, {ForecastSql.Columns}
            FROM tour_departures d JOIN tours t ON t.id = d.tour_id {ForecastSql.LatestJoin}
            WHERE {ForecastSql.AtRiskCondition} AND {DepartureSales.OnSaleSql} AND d.departure_date <= @until
            """);
        ScopeSql.AppendBranchFilter(sql, command, "d.operating_branch_id", scope);
        command.CommandText = sql.Append(" ORDER BY f.risk_probability DESC, d.departure_date LIMIT 30").ToString();
        command.Parameters.AddWithValue("@today", today);
        command.Parameters.AddWithValue("@until", today.AddDays(days));
        return await command.ReadAllAsync(r => new ForecastedDeparture(r.GetUInt64("id"), r.GetString("code"),
            r.GetDateOnly("departure_date"), r.GetInt32("min_guests"), r.GetInt32("capacity"), ForecastSql.Read(r)!), ct);
    }

    /// <summary>The real booking curve of one departure so far (same counting as the history).</summary>
    public async Task<IReadOnlyList<CurvePoint>> CurveAsync(ulong departureId, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand($"SELECT * FROM ({PaidOrders}) o WHERE o.departure_id = @id",
            connection);
        AddStatuses(command);
        command.Parameters.AddWithValue("@id", departureId);
        var orders = await command.ReadAllAsync(r => (Math.Max(0, Convert.ToInt32(r.GetValue(r.GetOrdinal("days_before")))),
            Convert.ToInt32(r.GetValue(r.GetOrdinal("guests")))), ct);
        var total = 0;
        return orders.GroupBy(o => o.Item1).OrderByDescending(g => g.Key)
            .Select(g => new CurvePoint(g.Key, total += g.Sum(o => o.Item2))).ToList();
    }
}
