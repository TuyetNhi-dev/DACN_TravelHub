using System.Text.Json;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Assistant;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.AdminAssistant.Tools;

/// <param name="Guests">Seats the request needs; departures with fewer seats left are skipped.</param>
public sealed record TourOptionQuery(string? Text, DateOnly? From, DateOnly? To, decimal? MaxPrice, int Guests);

/// <summary>One departure the customer could book today: its own price, dates and seats.</summary>
public sealed record TourOptionDto(string TourCode, string TourTitle, DateOnly DepartureDate, DateOnly ReturnDate,
    decimal AdultPrice, decimal? ChildPrice, int SeatsLeft);

/// <summary>
/// Tours on sale for a staff reply, from the same catalogue as the public pages (ITourCatalog). Only bookable
/// departures count (TourService.IsBookable: on sale before the cut-off, seats left), so a draft never offers a
/// date the customer cannot book.
/// </summary>
public sealed class TourOptionsTool(ITourCatalog catalog, VietnamClock clock) : IAdminTool
{
    public const int MaxOptions = 3;
    private const int ToursChecked = 5;
    private const int MaxGuests = 60;

    public string Name => "tour_options";
    public string Description => $"Tìm tối đa {MaxOptions} lịch khởi hành còn nhận khách (đúng giá, ngày, số chỗ hiện "
        + "tại) để soạn trả lời khách. Lọc theo từ khóa điểm đến, khoảng ngày khởi hành, giá người lớn tối đa, số khách.";
    public JsonElement Parameters { get; } = AdminToolSchemas.Object(new
    {
        query = new { type = "string", description = "Điểm đến hoặc tên tour, ví dụ \"Đà Lạt\"." },
        dateFrom = new { type = "string", description = "Khởi hành từ ngày (yyyy-MM-dd)." },
        dateTo = new { type = "string", description = "Khởi hành đến ngày (yyyy-MM-dd)." },
        maxPrice = new { type = "number", description = "Giá người lớn tối đa (VND)." },
        guests = new { type = "integer", description = "Số khách cần chỗ (mặc định 1)." },
    });
    public AdminRoleLevel MinimumRole => AdminRoleLevel.Staff;
    public bool InBriefing => false;

    public async Task<AdminToolResult> ExecuteAsync(AdminAccess access, JsonElement arguments, CancellationToken ct)
    {
        var options = await FindAsync(new TourOptionQuery(ToolArguments.Text(arguments, "query"),
            ToolArguments.Date(arguments, "dateFrom"), ToolArguments.Date(arguments, "dateTo"),
            ToolArguments.Price(arguments, "maxPrice"), ToolArguments.Int(arguments, "guests", 1, MaxGuests) ?? 1), ct);
        var data = JsonSerializer.SerializeToElement(new { count = options.Count, options }, AdminToolSchemas.JsonOptions);
        return new AdminToolResult(data, [], $"Lịch còn nhận khách phù hợp: {options.Count}.");
    }

    public async Task<IReadOnlyList<TourOptionDto>> FindAsync(TourOptionQuery query, CancellationToken ct)
    {
        var from = query.From is { } f && f > clock.Today ? f : clock.Today;
        var tours = await catalog.SearchAsync(new TourSearchQuery(query.Text, null, null, null, from, query.To,
            query.MaxPrice, null, null, null, null), ct);
        var options = new List<TourOptionDto>();
        foreach (var tour in tours.Take(ToursChecked))
        {
            var detail = await catalog.FindAsync(tour.Id, ct);
            if (detail is null) continue;
            options.AddRange(detail.Departures
                .Where(d => d.IsBookable && d.AvailableSeats >= query.Guests && d.DepartureDate >= from
                    && (query.To is null || d.DepartureDate <= query.To)
                    && (query.MaxPrice is null || d.AdultPrice <= query.MaxPrice))
                .Select(d => new TourOptionDto(tour.Code, tour.Title, d.DepartureDate, d.ReturnDate, d.AdultPrice,
                    d.ChildPrice, d.AvailableSeats)));
        }
        return options.OrderBy(o => o.DepartureDate).Take(MaxOptions).ToList();
    }
}
