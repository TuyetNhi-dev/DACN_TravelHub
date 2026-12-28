using MySqlConnector;
using TravelHub.Api.Data;

namespace TravelHub.Api.Features.Forecast;

/// <summary>The latest forecast of a departure aliased as <c>d</c>: one join and its columns, shared by the departure
/// list and the forecast readers so both always show the same row.</summary>
public static class ForecastSql
{
    public const string LatestJoin = """
         LEFT JOIN departure_forecasts f ON f.id = (SELECT x.id FROM departure_forecasts x WHERE x.departure_id = d.id
             ORDER BY x.computed_at DESC, x.id DESC LIMIT 1)
        """;

    public const string Columns = """
        f.id AS fc_id, f.method AS fc_method, f.predicted AS fc_predicted, f.low AS fc_low, f.high AS fc_high,
            f.demand AS fc_demand, f.demand_low AS fc_demand_low, f.demand_high AS fc_demand_high,
            f.risk AS fc_risk, f.risk_probability AS fc_probability, f.paid_now AS fc_paid_now,
            f.days_before AS fc_days_before, f.basis AS fc_basis, f.trained_on_simulated AS fc_simulated,
            f.computed_at AS fc_computed_at
        """;

    /// <summary>Departures whose latest forecast says they may end under min_guests.</summary>
    public const string AtRiskCondition = "f.risk IN ('high', 'medium')";

    public static DepartureForecastDto? Read(MySqlDataReader r)
    {
        if (r.IsDBNull(r.GetOrdinal("fc_id"))) return null;
        var predicted = r.GetNullableDecimal("fc_predicted");
        var probability = r.GetNullableDecimal("fc_probability");
        return new DepartureForecastDto(r.GetString("fc_method"), predicted is { } p ? (double)p : null,
            NullableInt(r, "fc_low"), NullableInt(r, "fc_high"), r.GetNullableString("fc_risk"),
            probability is { } q ? (double)q : null, r.GetInt32("fc_paid_now"), r.GetInt32("fc_days_before"),
            r.GetNullableString("fc_basis"), r.GetBoolean("fc_simulated"), r.GetUtcDateTime("fc_computed_at"),
            r.GetNullableDecimal("fc_demand") is { } demand ? (double)demand : null, NullableInt(r, "fc_demand_low"),
            NullableInt(r, "fc_demand_high"));
    }

    private static int? NullableInt(MySqlDataReader r, string column) =>
        r.IsDBNull(r.GetOrdinal(column)) ? null : Convert.ToInt32(r.GetValue(r.GetOrdinal(column)));
}
