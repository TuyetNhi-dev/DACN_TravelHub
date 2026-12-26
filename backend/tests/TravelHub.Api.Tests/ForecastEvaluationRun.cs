using System.Diagnostics;
using System.Globalization;
using System.Text;
using TravelHub.Api.Features.Forecast;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>Runs only with SAIHANH_FORECAST_EVAL=1: it reads the whole history and takes a while, so never in CI.
/// </summary>
public sealed class ForecastEvaluationFactAttribute : FactAttribute
{
    public const string OptInVariable = "SAIHANH_FORECAST_EVAL";

    public ForecastEvaluationFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(OptInVariable) != "1")
            Skip = $"Backtest of the demand forecast; set {OptInVariable}=1 to run (docs/forecast-evaluation.md).";
    }
}

/// <summary>
/// The rolling-origin backtest of docs/forecast-evaluation.md on the local database (read only):
///   SAIHANH_FORECAST_EVAL=1 Database__Name=saihanh_public dotnet test --filter ForecastEvaluationRun
/// Writes the result table to docs/forecast-evaluation-results.md (or SAIHANH_FORECAST_EVAL_OUT).
/// </summary>
public sealed class ForecastEvaluationRun
{
    /// <summary>The last nine months of past departures are tested; everything before is history to learn from.
    /// </summary>
    public const int TestDays = 270;

    [ForecastEvaluationFact]
    public async Task Backtest_the_three_methods_on_the_local_history()
    {
        var watch = Stopwatch.StartNew();
        var today = Clock.Today;
        var history = await new ForecastRepository(Connections()).HistoryAsync(today, CancellationToken.None);
        var testFrom = today.AddDays(-TestDays);
        var cases = new Backtester(new DemandForecaster(new SsaSeasonalForecaster()))
            .Run(history, Backtester.Marks, ForecastMethods.All, testFrom);
        var rows = ForecastMetrics.Table(cases);

        Assert.NotEmpty(rows);
        var text = Markdown(rows, history, testFrom, today, watch.Elapsed);
        await File.WriteAllTextAsync(OutputPath(), text);
    }

    private static string Markdown(IReadOnlyList<BacktestMetrics> rows, IReadOnlyList<DepartureCurve> history,
        DateOnly testFrom, DateOnly today, TimeSpan took)
    {
        var tested = history.Count(c => c.DepartureDate >= testFrom);
        var text = new StringBuilder()
            .AppendLine("# Kết quả backtest dự báo số khách (sinh tự động)").AppendLine()
            .AppendLine($"Chạy ngày {Day(today)} bằng `ForecastEvaluationRun`, engine SSA: {SsaSeasonalForecaster.Engine}, "
                + $"{took.TotalSeconds:0} giây. Không sửa tay file này; nhận xét ở forecast-evaluation.md.").AppendLine()
            .AppendLine($"- Lịch sử: {history.Count} lịch đã đi ({history.Count(c => c.IsSimulated)} mô phỏng, "
                + $"{history.Count(c => !c.IsSimulated)} thật).")
            .AppendLine($"- Tập kiểm tra: {tested} lịch khởi hành từ {Day(testFrom)} đến trước {Day(today)}; mỗi lịch "
                + "dự báo ở mốc còn 30, 14, 7 ngày chỉ với các lịch đã đi trước mốc đó.").AppendLine();
        foreach (var mark in Backtester.Marks)
        {
            var best = ForecastMetrics.BestByMae(rows, mark);
            text.AppendLine($"## Mốc còn {mark} ngày").AppendLine()
                .AppendLine("| Phương pháp | n | MAE | RMSE | MAPE (n') | Độ phủ 10–90% | Precision thiếu khách | Recall thiếu khách | Lịch thiếu thật |")
                .AppendLine("|---|---|---|---|---|---|---|---|---|");
            foreach (var row in rows.Where(r => r.Mark == mark))
                text.AppendLine($"| {(row.Method == best ? $"**{row.Method}**" : row.Method)} | {row.Count} | "
                    + $"{Num(row.Mae)} | {Num(row.Rmse)} | {Pct(row.Mape)} ({row.MapeCount}) | {Share(row.Coverage)} | "
                    + $"{Share(row.Precision)} | {Share(row.Recall)} | {row.ActualShort} |");
            text.AppendLine();
        }
        return text.AppendLine("In đậm: MAE thấp nhất ở mốc đó. MAPE bỏ các lịch có số cuối bằng 0 (n' là số lịch còn lại).")
            .ToString();
    }

    private static string OutputPath()
    {
        var custom = Environment.GetEnvironmentVariable("SAIHANH_FORECAST_EVAL_OUT");
        if (!string.IsNullOrWhiteSpace(custom)) return custom;
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "docs")))
            directory = directory.Parent;
        return Path.Combine(directory?.FullName ?? ".", "docs", "forecast-evaluation-results.md");
    }

    private static string Day(DateOnly day) => day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    private static string Num(double value) => value.ToString("0.00", CultureInfo.InvariantCulture);
    private static string Pct(double? value) => value is { } v ? v.ToString("0.0", CultureInfo.InvariantCulture) + "%" : "–";
    private static string Share(double? value) => value is { } v ? (100 * v).ToString("0", CultureInfo.InvariantCulture) + "%" : "–";
}
