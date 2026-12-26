using System.Globalization;
using System.Text.Json;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Forecast;

namespace TravelHub.Api.Features.AdminAssistant.Tools;

/// <summary>Departures the demand forecast flags as likely to end under min_guests, read from the stored forecasts
/// (departure_forecasts) of what the manager manages. Read only: it never recomputes or changes anything.</summary>
public sealed class DepartureForecastsTool(ForecastRepository forecasts, VietnamClock clock) : IAdminTool
{
    public const int HorizonDays = 30;

    public string Name => "departure_forecasts";
    public string Description => $"Dự báo số khách đã thanh toán ở ngày khởi hành cho các lịch trong {HorizonDays} ngày "
        + "tới thuộc phạm vi quản lý, chỉ những lịch có rủi ro không đủ khách tối thiểu (cao hoặc trung bình), kèm "
        + "khoảng dự báo. Đây là dự báo, không phải số chắc chắn.";
    public JsonElement Parameters => AdminToolSchemas.NoParameters;
    public AdminRoleLevel MinimumRole => AdminRoleLevel.Manager;
    public bool InBriefing => true;

    public async Task<AdminToolResult> ExecuteAsync(AdminAccess access, JsonElement arguments, CancellationToken ct)
    {
        var rows = await forecasts.AtRiskAsync(access.Manage, clock.Today, HorizonDays, ct);
        var tasks = rows.Select(row => new AdminBriefingTask(
            row.Forecast.Risk == ForecastRisk.High ? BriefingPriority.High : BriefingPriority.Medium,
            $"Dự báo thiếu khách: lịch {row.TourCode} ngày {row.DepartureDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}",
            Reason(row), new AdminCardDto(AdminCardKinds.Departure, "Dự báo lịch " + row.TourCode,
                $"/admin/departures/{row.DepartureId}/du-bao"))).ToList();
        return AdminToolSchemas.FromTasks("Lịch có nguy cơ thiếu khách (dự báo)", tasks);
    }

    private static string Reason(ForecastedDeparture row)
    {
        var f = row.Forecast;
        var simulated = f.TrainedOnSimulated ? " Mô hình huấn luyện trên dữ liệu mô phỏng." : "";
        return $"Dự báo {Math.Round(f.Predicted ?? 0)} khách ({f.Low}–{f.High}), tối thiểu {row.MinGuests}; hiện đã "
            + $"thanh toán {f.PaidNow}, còn {f.DaysBefore} ngày. Khả năng thiếu khách khoảng "
            + $"{Math.Round(100 * (f.RiskProbability ?? 0))}%.{simulated}";
    }
}
