using MySqlConnector;
using TravelHub.Api.Data;

namespace TravelHub.Api.Features.RevenueManagement;

/// <summary>Reading departure_fare_classes, inside an order's transaction or on its own connection, so the booking
/// and the pages always see a departure's classes the same way.</summary>
public static class FareClassSql
{
    /// <summary>The classes of each departure, dearest first; departures without classes are absent.</summary>
    public static async Task<Dictionary<ulong, IReadOnlyList<DepartureFareClass>>> ReadAsync(
        MySqlConnection connection, MySqlTransaction? transaction, IReadOnlyCollection<ulong> departureIds,
        CancellationToken ct)
    {
        if (departureIds.Count == 0) return [];
        await using var command = new MySqlCommand { Connection = connection, Transaction = transaction };
        var names = departureIds.Select((id, i) =>
        {
            command.Parameters.AddWithValue($"@d{i}", id);
            return $"@d{i}";
        }).ToList();
        command.CommandText = $"""
            SELECT departure_id, fare_class, class_rank, price_ratio, sales_until_days, protection_level,
                forecast_demand, computed_at
            FROM departure_fare_classes WHERE departure_id IN ({string.Join(", ", names)})
            ORDER BY departure_id, class_rank
            """;
        var rows = await command.ReadAllAsync(r => (r.GetUInt64("departure_id"), Read(r)), ct);
        return rows.GroupBy(row => row.Item1)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<DepartureFareClass>)g.Select(row => row.Item2).ToList());
    }

    private static DepartureFareClass Read(MySqlDataReader r) => new(r.GetString("fare_class"),
        Convert.ToInt32(r.GetValue(r.GetOrdinal("class_rank"))), r.GetDecimal("price_ratio"),
        r.GetNullableInt("sales_until_days"), Convert.ToInt32(r.GetValue(r.GetOrdinal("protection_level"))),
        r.GetNullableDecimal("forecast_demand") is { } demand ? (double)demand : null,
        r.GetNullableUtcDateTime("computed_at"));
}
