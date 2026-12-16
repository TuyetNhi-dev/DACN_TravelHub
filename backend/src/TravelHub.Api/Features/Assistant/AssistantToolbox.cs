using System.Globalization;
using System.Text.Json;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Tours;
using TravelHub.Api.Features.Weather;
using static TravelHub.Api.Features.Assistant.ToolArguments;

namespace TravelHub.Api.Features.Assistant;

/// <summary>
/// The tool allowlist. Anything else the model asks for is refused without running. Arguments are checked by
/// <see cref="ToolArguments"/>; a bad argument goes back to the model as an error, not a 500. Only public catalogue
/// data is read: no account, order or customer data is reachable from here.
/// </summary>
public sealed class AssistantToolbox(ITourCatalog catalog, AssistantKnowledge knowledge, AssistantHolidays holidays,
    IPlaceWeather weather, VietnamClock clock, ILogger<AssistantToolbox> logger)
{
    public const string SearchTours = "search_tours";
    public const string GetPolicy = "get_policy";
    public const string GetTourDetail = "get_tour_detail";
    public const string ListDepartures = "list_departures";
    public const string HolidayBreaks = "holiday_breaks";
    public const string SimilarTours = "similar_tours";
    public const string BudgetTours = "budget_tours";
    public const string WeatherForecast = "weather_forecast";
    public const int MaxDepartures = 8;
    public const int MaxDetailLines = 8;
    public const int MaxDescription = 500;
    /// <summary>A whole year by default: a question about 30/4 asked in December must still see April.</summary>
    public const int DefaultHolidayMonths = AssistantHolidays.MaxMonths;
    private const int MaxLoggedName = 40;
    private const string IsoDate = "yyyy-MM-dd";
    // camelCase like the public API, so "id" in a result matches the tourId the schemas ask for.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static readonly IReadOnlyList<AiToolDefinition> Definitions = AssistantToolSchemas.All;
    private static readonly HashSet<string> Allowed = Definitions.Select(d => d.Name).ToHashSet();

    public async Task<JsonElement> ExecuteAsync(AiToolCall call, AssistantFindings findings, CancellationToken ct)
    {
        if (!Allowed.Contains(call.Name)) return Refuse(call.Name);
        findings.AddTool(call.Name);
        try
        {
            return call.Name switch
            {
                SearchTours => await SearchToursAsync(call.Arguments, findings, ct),
                GetPolicy => FindPolicy(call.Arguments, findings),
                GetTourDetail => await TourDetailAsync(call.Arguments, findings, ct),
                ListDepartures => await DeparturesAsync(call.Arguments, findings, ct),
                HolidayBreaks => Holidays(call.Arguments, findings),
                SimilarTours => await SimilarAsync(call.Arguments, findings, ct),
                BudgetTours => await BudgetAsync(call.Arguments, findings, ct),
                WeatherForecast => await WeatherAsync(call.Arguments, findings, ct),
                _ => Refuse(call.Name),
            };
        }
        catch (ToolArgumentException exception)
        {
            return Error(exception.Message);
        }
        catch (ApiValidationException exception)
        {
            return Error(string.Join(" ", exception.Errors.SelectMany(pair => pair.Value)));
        }
    }

    public static JsonElement Error(string message) => JsonSerializer.SerializeToElement(new { error = message }, Json);

    /// <summary>
    /// The reply's cards: each shows its first listed departure and the seats left on it, read in one query after
    /// the turn so the figures are current, never taken from the model.
    /// </summary>
    public async Task<IReadOnlyList<AssistantTourCardDto>> CardsAsync(AssistantFindings findings, CancellationToken ct)
    {
        if (findings.Tours.Count == 0) return [];
        var seats = await catalog.SeatsAsync(findings.Tours.Select(t => t.Id).ToList(), ct);
        return findings.Tours.Select(tour =>
        {
            DateOnly? next = tour.UpcomingDepartureDates.Count > 0 ? tour.UpcomingDepartureDates[0] : null;
            var left = seats.Where(s => s.TourId == tour.Id && s.DepartureDate == next).Select(s => s.SeatsLeft)
                .DefaultIfEmpty().Max();
            return new AssistantTourCardDto(tour, next, left > 0 ? left : null);
        }).ToList();
    }

    private JsonElement Refuse(string name)
    {
        logger.LogWarning("Assistant model asked for a tool outside the allowlist: {Tool}",
            name.Length > MaxLoggedName ? name[..MaxLoggedName] : name);
        return Error("Công cụ này không được phép. Chỉ dùng các công cụ đã khai báo.");
    }

    private async Task<JsonElement> SearchToursAsync(JsonElement args, AssistantFindings findings, CancellationToken ct)
    {
        var query = new TourSearchQuery(Text(args, "query"), null, Days(args, "minDays"), Days(args, "maxDays"),
            Date(args, "dateFrom"), Date(args, "dateTo"), Price(args, "maxPrice"), null, null, 1,
            AssistantRules.ToursPerSearch, Text(args, "departureRegion"));
        var tours = InRange(await catalog.SearchAsync(query, ct), query.DateFrom, query.DateTo);
        findings.AddTours(tours);
        // Prices and dates are left out on purpose: the model cannot repeat what it never sees; the cards show them.
        return JsonSerializer.SerializeToElement(new
        {
            count = tours.Count,
            tours = tours.Select(t => new
            {
                t.Id, t.Code, t.Title, t.Destination, t.DepartureFrom, t.DurationDays, t.DurationNights,
                hasOpenDepartures = t.UpcomingDepartureDates.Count > 0,
            }),
            note = tours.Count == 0 ? "Không có tour phù hợp." : "Các tour này được hiển thị cho khách dưới dạng thẻ.",
        }, Json);
    }

    /// <summary>
    /// With a date filter, a card's departure dates are narrowed to that window, so "tháng 12" shows a December date
    /// rather than an earlier one. Still catalogue data; a tour with no date in the window is dropped, never shown
    /// with a date outside it.
    /// </summary>
    public static IReadOnlyList<TourSummaryDto> InRange(IReadOnlyList<TourSummaryDto> tours, DateOnly? from,
        DateOnly? to)
    {
        if (from is null && to is null) return tours;
        return tours.Select(tour => tour with
            {
                UpcomingDepartureDates = tour.UpcomingDepartureDates
                    .Where(d => (from is null || d >= from) && (to is null || d <= to)).ToList(),
            })
            .Where(tour => tour.UpcomingDepartureDates.Count > 0).ToList();
    }

    private JsonElement FindPolicy(JsonElement args, AssistantFindings findings)
    {
        var topic = Text(args, "topic") ?? throw new ToolArgumentException("Thiếu topic.");
        var entries = knowledge.Search(topic);
        foreach (var entry in entries) findings.AddSource(entry.Title, entry.Url);
        return JsonSerializer.SerializeToElement(new
        {
            count = entries.Count,
            results = entries.Select(e =>
                new { e.Title, e.Url, text = Clip(e.Text, AssistantKnowledge.MaxTextLength) }),
        }, Json);
    }

    private async Task<JsonElement> TourDetailAsync(JsonElement args, AssistantFindings findings, CancellationToken ct)
    {
        if (await catalog.FindAsync(TourId(args), ct) is not { } detail) return NotOnSale();
        findings.AddTours([detail.Tour]);
        var tour = detail.Tour;
        return JsonSerializer.SerializeToElement(new
        {
            tour.Id, tour.Code, tour.Title, tour.Destination, tour.DepartureFrom, tour.DurationDays,
            tour.DurationNights, tour.Transport, priceFrom = tour.BasePrice,
            description = tour.Description is { } text ? Clip(text, MaxDescription) : null,
            itinerary = detail.Itinerary.Take(MaxDetailLines).Select(day => $"Ngày {day.DayNumber}: {day.Title}"),
            included = detail.Inclusions.Included.Take(MaxDetailLines),
            excluded = detail.Inclusions.Excluded.Take(MaxDetailLines),
            bookableDepartures = detail.Departures.Count(d => d.IsBookable),
            note = "priceFrom là giá từ mỗi khách (VND); giá từng ngày xem bằng list_departures.",
        }, Json);
    }

    private async Task<JsonElement> DeparturesAsync(JsonElement args, AssistantFindings findings, CancellationToken ct)
    {
        var tourId = TourId(args);
        var month = Month(args, "month");
        if (await catalog.FindAsync(tourId, ct) is not { } detail) return NotOnSale();
        var to = month?.AddMonths(1).AddDays(-1);
        findings.AddTours(InRange([detail.Tour], month, to));
        var departures = detail.Departures
            .Where(d => d.IsBookable && (month is null || (d.DepartureDate >= month && d.DepartureDate <= to)))
            .Take(MaxDepartures)
            .Select(d => new
            {
                departureDate = Iso(d.DepartureDate), returnDate = Iso(d.ReturnDate),
                d.DepartureFrom, d.AvailableSeats, d.AdultPrice, d.ChildPrice, d.IsNonRefundable,
            }).ToList();
        return JsonSerializer.SerializeToElement(new
        {
            tour = detail.Tour.Title, count = departures.Count, departures,
            note = departures.Count == 0 ? "Không có lịch khởi hành còn chỗ trong khoảng này." : "Giá VND mỗi khách.",
        }, Json);
    }

    private JsonElement Holidays(JsonElement args, AssistantFindings findings)
    {
        var months = Int(args, "months", 1, AssistantHolidays.MaxMonths) ?? DefaultHolidayMonths;
        var breaks = holidays.Upcoming(clock.Today, months);
        findings.AddSource("Kỳ nghỉ lễ sắp tới", AssistantHolidays.PageUrl);
        return JsonSerializer.SerializeToElement(new
        {
            count = breaks.Count,
            breaks = breaks.Select(b => new
            {
                start = Iso(b.Start), end = Iso(b.End), b.Days, b.HolidayNames,
                b.ScheduleNote,
                bridge = b.Bridge is { } bridge
                    ? new { leaveDate = Iso(bridge.LeaveDate), totalDays = bridge.Days }
                    : null,
            }),
            note = "Chỉ tính ngày nghỉ theo luật và cuối tuần; lịch nghỉ bù do Chính phủ công bố hằng năm.",
        }, Json);
    }

    private async Task<JsonElement> SimilarAsync(JsonElement args, AssistantFindings findings, CancellationToken ct)
    {
        var similar = await catalog.SimilarAsync(TourId(args), ct);
        findings.AddTours(similar.Select(s => s.Tour));
        return JsonSerializer.SerializeToElement(new
        {
            count = similar.Count,
            tours = similar.Select(s => new
            {
                s.Tour.Id, s.Tour.Title, s.Tour.Destination, s.Tour.DurationDays, s.Reasons,
            }),
            note = similar.Count == 0 ? "Chưa có tour tương tự đang mở bán." : "Các tour này được hiển thị dạng thẻ.",
        }, Json);
    }

    private static string Iso(DateOnly date) => date.ToString(IsoDate, CultureInfo.InvariantCulture);

    /// <summary>
    /// The same ranking as GET /api/tours/budget. Totals and dates come from it, so the model may quote them; cards
    /// show the chosen departure.
    /// </summary>
    private async Task<JsonElement> BudgetAsync(JsonElement args, AssistantFindings findings, CancellationToken ct)
    {
        var budget = Price(args, "budget") ?? throw new ToolArgumentException("Thiếu budget (tổng ngân sách VND).");
        var query = new TourBudgetQuery(Number(budget), Count(args, "adults"), Count(args, "children"),
            Count(args, "infants"), Text(args, "departureRegion"), Text(args, "month"), Text(args, "destination"));
        var result = await catalog.BudgetAsync(query, ct);
        findings.AddTours(result.Fits.Concat(result.Stretch).Select(item => item.Tour));
        object Item(BudgetTourDto item) => new
        {
            item.Tour.Id, item.Tour.Title, item.Tour.Destination, item.Tour.DurationDays,
            departureDate = Iso(item.DepartureDate), item.Total, item.Difference, item.Reason,
        };
        return JsonSerializer.SerializeToElement(new
        {
            party = result.Party, budget = result.Budget,
            fits = result.Fits.Select(Item), stretch = result.Stretch.Select(Item),
            note = result.Fits.Count + result.Stretch.Count == 0
                ? "Không có tour phù hợp ngân sách; gợi ý tăng ngân sách hoặc bỏ lọc tháng."
                : "fits: vừa ngân sách; stretch: vượt tối đa 10%. Tổng chưa trừ mã giảm giá.",
        }, Json);
    }

    /// <summary>
    /// Open-Meteo through the same service as the tour page: day forecast within 16 days, else a past-years monthly
    /// average the model must call a reference. The source is credited under the reply (CC BY 4.0).
    /// </summary>
    private async Task<JsonElement> WeatherAsync(JsonElement args, AssistantFindings findings, CancellationToken ct)
    {
        var place = Text(args, "location") ?? throw new ToolArgumentException("Thiếu location (tên điểm đến).");
        var date = Date(args, "date") ?? throw new ToolArgumentException("Thiếu date (YYYY-MM-DD).");
        if (date < clock.Today) throw new ToolArgumentException("date đã qua; chỉ xem thời tiết từ hôm nay.");
        if (await weather.ForPlaceAsync(place, date, ct) is not { } report)
            return Error($"Hành chưa có dữ liệu thời tiết cho {place} vào ngày này.");
        findings.AddSource($"Dữ liệu thời tiết: {report.SourceName} (CC BY 4.0)", report.SourceUrl);
        return JsonSerializer.SerializeToElement(new
        {
            report.Place, report.Mode,
            days = report.Days.Select(d => new { date = Iso(d.Date), d.TempMax, d.TempMin, d.RainChance, d.Summary }),
            month = report.Month,
            note = report.Mode == WeatherModes.Daily
                ? "Dự báo theo ngày (°C, rainChance là % khả năng mưa); dự báo có thể thay đổi."
                : "Ngày này ngoài khoảng dự báo 16 ngày: đây là trung bình tháng của các năm trước (°C, "
                    + "rainyDayPercent là % số ngày có mưa). Phải nói rõ chỉ để tham khảo, không phải dự báo.",
        }, Json);
    }

    private static string? Count(JsonElement args, string name) =>
        Int(args, name, 0, BookingLimits.MaxTourTravelers)?.ToString(CultureInfo.InvariantCulture);

    private static string Number(decimal value) => value.ToString("0", CultureInfo.InvariantCulture);

    private static JsonElement NotOnSale() => Error("Tour không tồn tại hoặc đã ngừng mở bán.");

    private static string Clip(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";
}
