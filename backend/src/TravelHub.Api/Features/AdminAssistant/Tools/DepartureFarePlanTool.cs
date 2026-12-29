using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.RevenueManagement;

namespace TravelHub.Api.Features.AdminAssistant.Tools;

/// <summary>Which departure the manager asked about; all null = the list of departures keeping seats.</summary>
public sealed record FarePlanQuery(ulong? DepartureId, string? TourCode, DateOnly? Date)
{
    public bool IsLookup => DepartureId is not null || TourCode is not null || Date is not null;
}

/// <summary>Fare allocation from the stored nightly plan (departure_fare_classes), of what the manager manages: one
/// departure by id or tour code + date, or the departures keeping seats for dearer classes. Read only.</summary>
public sealed class DepartureFarePlanTool(FareClassRepository fareClasses, IOptions<RevenueManagementOptions> options,
    VietnamClock clock) : IAdminTool
{
    public const string ToolName = "departure_fare_plan";
    public const int HorizonDays = 60;
    public const int MaxDepartures = 15;
    public const int MaxCards = AdminAssistantRules.MaxCards;
    private static readonly string[] DateFormats = ["yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy"];

    public string Name => ToolName;
    public string Description => "Phân bổ chỗ theo hạng giá: từng hạng có giá, hạn mua, nhu cầu dự báo còn lại, mức giữ "
        + "chỗ, đã bán và trạng thái (đang bán, chạm giới hạn, hết hạn mua). Hỏi một lịch cụ thể thì truyền departureId "
        + "hoặc tourCode + date (bất kể còn bao nhiêu ngày). Không truyền gì: các lịch trong "
        + $"{HorizonDays} ngày tới đang giữ chỗ cho hạng giá cao. Chỉ trong phạm vi quản lý. Khi chưa bật bán theo "
        + "hạng, đây chỉ là gợi ý.";
    public JsonElement Parameters { get; } = AdminToolSchemas.Object(new
    {
        departureId = new { type = "integer", description = "Mã số lịch khởi hành, nếu biết." },
        tourCode = new { type = "string", description = "Mã tour, ví dụ SH-MB-008." },
        date = new { type = "string", description = "Ngày khởi hành dạng yyyy-MM-dd." },
    });
    public AdminRoleLevel MinimumRole => AdminRoleLevel.Manager;
    public bool InBriefing => false;

    public async Task<AdminToolResult> ExecuteAsync(AdminAccess access, JsonElement arguments, CancellationToken ct)
    {
        var query = Read(arguments);
        var today = clock.Today;
        // A named departure is answered whatever its date; only the overview is limited to the next HorizonDays.
        var departures = await fareClasses.OnSaleAsync(access.Manage, today,
            query.IsLookup ? null : today.AddDays(HorizonDays), ct);
        var ids = departures.Select(d => d.Id).ToList();
        var classes = await fareClasses.ListAsync(ids, ct);
        var chosen = query.IsLookup
            ? departures.Where(d => Matches(d, query)).ToList()
            : departures.Where(d => IsProtecting(classes[d.Id], d, today)).ToList();
        if (query.IsLookup && chosen.Count == 0)
            throw ApiException.NotFound("Không tìm thấy lịch này trong phạm vi của bạn, hoặc lịch không còn bán "
                + "hay chưa có hạng giá.");
        return await ResultAsync(chosen.Take(MaxDepartures).ToList(), classes, today, ct);
    }

    private async Task<AdminToolResult> ResultAsync(IReadOnlyList<ClassedDeparture> departures,
        IReadOnlyDictionary<ulong, IReadOnlyList<DepartureFareClass>> classes, DateOnly today, CancellationToken ct)
    {
        var settings = options.Value;
        var sold = await fareClasses.SoldAsync(departures.Select(d => d.Id).ToList(), ct);
        var plans = departures.Select(d => (Departure: d, Plan: FareAllocation.Build(
            d.Id.ToString(CultureInfo.InvariantCulture), classes[d.Id], sold.GetValueOrDefault(d.Id)
            ?? new Dictionary<string, int>(), d.AdultPrice, d.SeatsLeft, d.DepartureDate, today, settings))).ToList();
        var data = JsonSerializer.SerializeToElement(new
        {
            sellingByClass = settings.FareClassesEnabled,
            count = plans.Count,
            departures = plans.Select(p => new
            {
                p.Departure.TourCode, p.Departure.DepartureDate, p.Plan.SeatsLeft, p.Plan.ComputedAt, p.Plan.Classes,
            }),
        }, AdminToolSchemas.JsonOptions);
        var cards = plans.Take(MaxCards).Select(p => new AdminCardDto(AdminCardKinds.Departure,
            "Phân bổ chỗ lịch " + p.Departure.TourCode, $"/admin/departures/{p.Departure.Id}/du-bao")).ToList();
        var mode = settings.FareClassesEnabled ? "" : " (chế độ gợi ý)";
        return new AdminToolResult(data, cards, plans.Count == 0
            ? $"Không có lịch nào đang giữ chỗ cho hạng giá cao{mode}."
            : $"{plans.Count} lịch, phân bổ chỗ theo hạng giá{mode}.");
    }

    private static bool IsProtecting(IReadOnlyList<DepartureFareClass> list, ClassedDeparture d, DateOnly today) =>
        list.Any(c => c.ProtectionLevel > 0 && FareClassRules.IsBeforeDeadline(c, d.DepartureDate, today));

    private static bool Matches(ClassedDeparture d, FarePlanQuery query) =>
        (query.DepartureId is null || d.Id == query.DepartureId)
        && (query.TourCode is null || string.Equals(d.TourCode, query.TourCode, StringComparison.OrdinalIgnoreCase))
        && (query.Date is null || d.DepartureDate == query.Date);

    /// <summary>Arguments come from the model: anything malformed is a 400 it can read, never a guess.</summary>
    public static FarePlanQuery Read(JsonElement arguments)
    {
        ulong? id = arguments.TryGetProperty("departureId", out var rawId) ? rawId.ValueKind switch
        {
            JsonValueKind.Number when rawId.TryGetUInt64(out var n) => n,
            JsonValueKind.String when ulong.TryParse(rawId.GetString(), out var n) => n,
            JsonValueKind.Null => null,
            _ => throw ApiException.BadRequest("departureId phải là số."),
        } : null;
        var code = arguments.TryGetProperty("tourCode", out var rawCode) && rawCode.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(rawCode.GetString()) ? rawCode.GetString()!.Trim() : null;
        DateOnly? date = null;
        if (arguments.TryGetProperty("date", out var rawDate) && rawDate.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(rawDate.GetString()))
            date = DateOnly.TryParseExact(rawDate.GetString()!.Trim(), DateFormats, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var parsed) ? parsed
                : throw ApiException.BadRequest("date phải có dạng yyyy-MM-dd.");
        return new FarePlanQuery(id, code, date);
    }
}
