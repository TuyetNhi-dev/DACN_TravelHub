using System.Globalization;
using System.Text;
using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Forecast;
using TravelHub.Api.Features.RevenueManagement;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>Runs only with SAIHANH_RM_EXPERIMENT=1: it reads the local database and writes files.</summary>
public sealed class RevenueExperimentFactAttribute : FactAttribute
{
    public const string OptInVariable = "SAIHANH_RM_EXPERIMENT";

    public RevenueExperimentFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(OptInVariable) != "1")
            Skip = $"Revenue management experiment; set {OptInVariable}=1 to run "
                + "(docs/research/revenue-management.md).";
    }
}

/// <summary>
/// The Monte Carlo experiment of docs/research/revenue-management.md (reads the database, writes nothing to it):
///   SAIHANH_RM_EXPERIMENT=1 Database__Name=saihanh_public dotnet test --filter RevenueExperimentRun
/// Writes docs/research/rm-results.csv (or SAIHANH_RM_EXPERIMENT_OUT); docs/research/rm-plots.py draws the charts.
/// </summary>
public sealed class RevenueExperimentRun
{
    public const int Iterations = 10_000;
    public const int BaseSeed = 20_261_228;

    /// <summary>Departures on sale with a pickup forecast, picked for their forecast demand over seats left: low
    /// (384, 0.33), middle (341, 0.54), high (201, 0.90; 873, 0.93). No forecast in saihanh_public exceeds the seats.
    /// </summary>
    public static readonly ulong[] DepartureIds = [384, 341, 201, 873];

    /// <summary>z of the 90th percentile: the forecast's 10%–90% band spans 2·1.2816·σ for normal errors.</summary>
    private const double BandZ = 1.281552;

    [RevenueExperimentFact]
    public async Task Compare_the_four_policies()
    {
        var departures = await ReadDeparturesAsync();
        Assert.Equal(DepartureIds.Length, departures.Count);
        var scenarios = RevenueScenarios.All(departures, BaseSeed);
        var rows = scenarios.SelectMany(s => PolicyMetrics.For(s, RevenueSimulation.Run(s, Iterations))).ToList();
        Assert.All(rows.Where(r => r.Runs.Policy != RevenuePolicy.Hindsight),
            r => Assert.True(r.ShareOfHindsight.Mean <= 100 + 1e-9));
        await File.WriteAllTextAsync(OutputPath(), RevenueCsv.Write(rows));
    }

    private static async Task<List<ForecastDeparture>> ReadDeparturesAsync()
    {
        await using var connection = await Connections().OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand($"""
            SELECT d.id, t.code, d.capacity, d.adult_price, f.predicted, f.low, f.high, f.paid_now
            FROM tour_departures d JOIN tours t ON t.id = d.tour_id {ForecastSql.LatestJoin}
            WHERE d.id IN (@a, @b, @c, @d) AND f.predicted IS NOT NULL ORDER BY d.id
            """, connection);
        foreach (var (name, id) in new[] { "@a", "@b", "@c", "@d" }.Zip(DepartureIds))
            command.Parameters.AddWithValue(name, id);
        return await command.ReadAllAsync(r =>
        {
            var paid = r.GetInt32("paid_now");
            return new ForecastDeparture(r.GetUInt64("id"), r.GetString("code"), r.GetInt32("capacity") - paid,
                r.GetDecimal("adult_price"), (double)r.GetDecimal("predicted") - paid,
                (r.GetInt32("high") - r.GetInt32("low")) / (2 * BandZ));
        }, CancellationToken.None);
    }

    private static string OutputPath() => Environment.GetEnvironmentVariable("SAIHANH_RM_EXPERIMENT_OUT")
        ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../docs/research/rm-results.csv"));
}

/// <summary>A departure as the experiment uses it: seats left and the forecast of the guests still to come.</summary>
public sealed record ForecastDeparture(ulong Id, string Code, int SeatsLeft, decimal TourPrice, double MeanDemand,
    double DemandStdDev);

/// <summary>The scenarios: the real departures, a synthetic base, and one-at-a-time sensitivity around that base.
/// </summary>
public static class RevenueScenarios
{
    public const int SyntheticSeats = 100;
    public const decimal SyntheticPrice = 5_000_000m;
    public const double BaseLoad = 1.2;
    public const double CoefficientOfVariation = 0.3;
    public static readonly double[] LowPriceRatios = [0.5, 0.6, 0.7, 0.8, 0.9];
    public static readonly double[] Loads = [0.6, 1.0, 1.4];
    public static readonly double[] ErrorFactors = [0.5, 1, 2];
    public static readonly int[] CheckpointCounts = [1, 5, 10, 30];

    private const int K = RevenueSimulation.DefaultCheckpoints;

    public static IReadOnlyList<RevenueScenario> All(IReadOnlyList<ForecastDeparture> departures, int seed)
    {
        var options = new RevenueManagementOptions();
        var specs = new List<(string Group, string Name, int Seats, IReadOnlyList<FareClass> Classes, double K,
            int Checkpoints)>();
        foreach (var d in departures)
            specs.Add(("real", $"{d.Code} #{d.Id}", d.SeatsLeft, options.Split(d.TourPrice, d.MeanDemand,
                d.DemandStdDev), 1, K));
        specs.Add(("synthetic", "base", SyntheticSeats, Synthetic(options, BaseLoad), 1, K));
        foreach (var x in LowPriceRatios)
            specs.Add(("price_ratio", F(x), SyntheticSeats, Synthetic(WithLowRatio(x), BaseLoad), 1, K));
        foreach (var load in Loads)
            specs.Add(("demand_level", F(load), SyntheticSeats, Synthetic(options, load), 1, K));
        foreach (var k in ErrorFactors)
            specs.Add(("forecast_error", F(k), SyntheticSeats, Synthetic(options, BaseLoad), k, K));
        // Appended last so every earlier scenario keeps its seed.
        foreach (var checkpoints in CheckpointCounts)
            specs.Add(("checkpoints", checkpoints.ToString(CultureInfo.InvariantCulture), SyntheticSeats,
                Synthetic(options, BaseLoad), 1, checkpoints));
        var orders = Enum.GetValues<ArrivalOrder>();
        return specs.SelectMany(s => orders.Select(o => (s, o)))
            .Select((x, i) => new RevenueScenario(x.s.Group, x.s.Name, x.s.Seats, x.s.Classes, x.s.K, x.o, seed + i,
                x.s.Checkpoints))
            .ToList();
    }

    private static IReadOnlyList<FareClass> Synthetic(RevenueManagementOptions options, double load)
    {
        var mean = load * SyntheticSeats;
        return options.Split(SyntheticPrice, mean, CoefficientOfVariation * mean);
    }

    /// <summary>Lowest fare at <paramref name="x"/> of the top fare, the middle one halfway between.</summary>
    private static RevenueManagementOptions WithLowRatio(double x)
    {
        var options = new RevenueManagementOptions { FareClasses = RevenueManagementOptions.Defaults() };
        options.FareClasses[1].PriceRatio = (1 + x) / 2;
        options.FareClasses[2].PriceRatio = x;
        return options;
    }

    private static string F(double value) => value.ToString("0.0#", CultureInfo.InvariantCulture);
}

public static class RevenueCsv
{
    private const string Header = "group,scenario,order,seats,mean_demand,sd_demand,error_factor,checkpoints,"
        + "prices,policy,protection_levels,iterations,seed,revenue_mean,revenue_ci95,uplift_vs_fcfs_pct,uplift_ci95,"
        + "pct_of_hindsight,pct_of_hindsight_ci95,load_factor_pct,load_factor_ci95,high_spill_mean,high_spill_ci95";

    public static string Write(IReadOnlyList<PolicyMetrics> rows)
    {
        var text = new StringBuilder().AppendLine(Header);
        foreach (var r in rows) text.AppendLine(string.Join(',', Cells(r)));
        return text.ToString();
    }

    private static IEnumerable<string> Cells(PolicyMetrics r)
    {
        var s = r.Scenario;
        string N(double v, string format = "0.###") => v.ToString(format, CultureInfo.InvariantCulture);
        return
        [
            s.Group, s.Name, s.Order.ToString(), N(s.Seats), N(s.Forecast.Sum(c => c.MeanDemand), "0.##"),
            N(Math.Sqrt(s.Forecast.Sum(c => c.DemandStdDev * c.DemandStdDev)), "0.##"), N(s.ErrorFactor), N(s.Checkpoints),
            string.Join('|', s.Forecast.Select(c => N((double)c.Price, "0"))), r.Runs.Policy.ToString(),
            r.Runs.Plan is { } plan ? string.Join('|', plan.ProtectionLevels) : "",
            N(r.Runs.Revenue.Length), N(s.Seed), N(r.Revenue.Mean, "0"), N(r.Revenue.HalfWidth, "0"),
            N(r.UpliftVsFcfs.Mean), N(r.UpliftVsFcfs.HalfWidth), N(r.ShareOfHindsight.Mean),
            N(r.ShareOfHindsight.HalfWidth), N(r.LoadFactor.Mean), N(r.LoadFactor.HalfWidth), N(r.HighSpill.Mean),
            N(r.HighSpill.HalfWidth),
        ];
    }
}
