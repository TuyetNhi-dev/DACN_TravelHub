using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.RevenueManagement;

namespace TravelHub.Api.Features.AdminAssistant.Tools;

/// <summary>Departures of what the manager manages that keep seats for dearer fare classes, from the stored nightly
/// plan (departure_fare_classes). Read only: it never recomputes or changes a limit.</summary>
public sealed class DepartureFarePlanTool(FareClassRepository fareClasses, IOptions<RevenueManagementOptions> options,
    VietnamClock clock) : IAdminTool
{
    public const string ToolName = "departure_fare_plan";
    public const int HorizonDays = 60;
    public const int MaxDepartures = 15;

    public string Name => ToolName;
    public string Description => $"Phân bổ chỗ theo hạng giá của các lịch trong {HorizonDays} ngày tới thuộc phạm vi "
        + "quản lý mà đang giữ chỗ cho hạng giá cao: từng hạng có giá, hạn mua, nhu cầu dự báo còn lại, mức giữ chỗ, "
        + "đã bán và trạng thái (đang bán, chạm giới hạn, hết hạn mua). Khi chưa bật bán theo hạng, đây chỉ là gợi ý.";
    public JsonElement Parameters => AdminToolSchemas.NoParameters;
    public AdminRoleLevel MinimumRole => AdminRoleLevel.Manager;
    public bool InBriefing => false;

    public async Task<AdminToolResult> ExecuteAsync(AdminAccess access, JsonElement arguments, CancellationToken ct)
    {
        var today = clock.Today;
        var settings = options.Value;
        var departures = await fareClasses.OnSaleAsync(access.Manage, today, today.AddDays(HorizonDays), ct);
        var ids = departures.Select(d => d.Id).ToList();
        var classes = await fareClasses.ListAsync(ids, ct);
        var sold = await fareClasses.SoldAsync(ids, ct);
        var plans = departures
            .Where(d => classes.TryGetValue(d.Id, out var list) && list.Any(c => c.ProtectionLevel > 0
                && FareClassRules.IsBeforeDeadline(c, d.DepartureDate, today)))
            .Take(MaxDepartures)
            .Select(d => (Departure: d, Plan: FareAllocation.Build(d.Id.ToString(CultureInfo.InvariantCulture),
                classes[d.Id], sold.GetValueOrDefault(d.Id) ?? new Dictionary<string, int>(), d.AdultPrice,
                d.SeatsLeft, d.DepartureDate, today, settings)))
            .ToList();
        var data = JsonSerializer.SerializeToElement(new
        {
            sellingByClass = settings.FareClassesEnabled,
            count = plans.Count,
            departures = plans.Select(p => new
            {
                p.Departure.TourCode, p.Departure.DepartureDate, p.Plan.SeatsLeft, p.Plan.ComputedAt, p.Plan.Classes,
            }),
        }, AdminToolSchemas.JsonOptions);
        var cards = plans.Select(p => new AdminCardDto(AdminCardKinds.Departure,
            "Phân bổ chỗ lịch " + p.Departure.TourCode, $"/admin/departures/{p.Departure.Id}/du-bao")).ToList();
        var mode = settings.FareClassesEnabled ? "" : " (chế độ gợi ý)";
        return new AdminToolResult(data, cards, plans.Count == 0
            ? $"Không có lịch nào đang giữ chỗ cho hạng giá cao{mode}."
            : $"{plans.Count} lịch đang giữ chỗ cho hạng giá cao{mode}.");
    }
}
