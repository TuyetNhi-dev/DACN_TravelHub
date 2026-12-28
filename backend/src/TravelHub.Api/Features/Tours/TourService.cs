using Microsoft.Extensions.Options;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.RevenueManagement;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;

namespace TravelHub.Api.Features.Tours;

/// <param name="revenue">With <paramref name="fareClasses"/>, null where a test builds the service by hand.</param>
public sealed class TourService(TourRepository repository, VietnamClock clock, IOptions<BookingOptions> options,
    IOptions<RevenueManagementOptions>? revenue = null, FareClassRepository? fareClasses = null)
{
    /// <summary>Codes of the regions table (seeds/002); the customer's departure choice maps onto them.</summary>
    public static readonly IReadOnlySet<string> RegionCodes = new HashSet<string> { "NORTH", "CENTRAL", "SOUTH" };

    /// <summary>Every matching published tour (no paging), as GET /api/tours answers without page.</summary>
    public async Task<IReadOnlyList<TourSummaryDto>> ListAsync(TourSearchQuery query, CancellationToken ct) =>
        await repository.SearchAsync(clock.Today, await ParseAsync(query, ct), null, ct);

    public async Task<(IReadOnlyList<TourSummaryDto> Rows, int Total)> ListPagedAsync(TourSearchQuery query,
        int page, int pageSize, CancellationToken ct)
    {
        var search = await ParseAsync(query, ct);
        var today = clock.Today;
        var total = await repository.CountAsync(today, search, ct);
        var rows = await repository.SearchAsync(today, search, ((page - 1) * pageSize, pageSize), ct);
        return (rows, total);
    }

    /// <summary>Validates the query, then turns a departure region into the ids of its departure locations.</summary>
    private async Task<TourSearch> ParseAsync(TourSearchQuery query, CancellationToken ct)
    {
        var search = TourSearchRules.Parse(query);
        if (search.DepartureRegion is not { } region) return search;
        var locations = await repository.ListDepartureLocationsAsync(ct);
        return search with
        {
            DepartureLocationIds = locations.Where(l => DepartureRegions.Contains(region, l.Name)).Select(l => l.Id)
                .ToList(),
        };
    }

    /// <summary>
    /// The /tours date filter: tours per departure day of one month, under every other filter of the list. Its own
    /// dateFrom/dateTo and the sort do not apply: the calendar is how the day gets chosen.
    /// </summary>
    public async Task<IReadOnlyList<TourDayCountDto>> CountByDepartureDayAsync(TourSearchQuery query, string? month,
        CancellationToken ct)
    {
        var today = clock.Today;
        var first = TourSearchRules.ParseCalendarMonth(month, today);
        var search = await ParseAsync(query with { DateFrom = null, DateTo = null, Sort = null }, ct);
        return await repository.CountByDepartureDayAsync(today, search, first, first.AddMonths(1), ct);
    }

    /// <summary>Search box suggestions (ROADMAP 8.2); too short a text answers empty without touching the database.</summary>
    public async Task<TourSuggestionsDto> SuggestAsync(string? q, CancellationToken ct)
    {
        if (TourSearchRules.ParseSuggestion(q) is not { } text) return TourSuggestionsDto.Empty;
        var destinations = await repository.SuggestDestinationsAsync(text, TourSearchRules.SuggestDestinationLimit, ct);
        var tours = await repository.SuggestToursAsync(text, TourSearchRules.SuggestTourLimit, ct);
        return new TourSuggestionsDto(destinations, tours);
    }

    public Task<IReadOnlyList<TourDestinationDto>> ListDestinationsAsync(CancellationToken ct) =>
        repository.ListDestinationsAsync(ct);

    public const int DefaultSoonDays = 14;
    public const int MaxSoonDays = 30;
    public const int DefaultSoonLimit = 8;
    public const int MaxSoonLimit = 20;

    /// <summary>
    /// Bookable departures within the next <paramref name="days"/> days; out-of-range values are clamped,
    /// like the page size of GET /api/tours.
    /// </summary>
    public async Task<IReadOnlyList<UpcomingDepartureDto>> ListDepartingSoonAsync(int? days, int? limit,
        CancellationToken ct)
    {
        var today = clock.Today;
        var window = Math.Clamp(days ?? DefaultSoonDays, 1, MaxSoonDays);
        var size = Math.Clamp(limit ?? DefaultSoonLimit, 1, MaxSoonLimit);
        var rows = await repository.ListDepartingSoonAsync(today, today.AddDays(window), size, ct);
        return rows.Select(row => ToUpcoming(row, today)).ToList();
    }

    public static UpcomingDepartureDto ToUpcoming(UpcomingDepartureRow row, DateOnly today) => new(
        row.DepartureId,
        row.TourId,
        row.TourCode,
        row.TourTitle,
        row.Destination,
        row.DepartureFrom,
        row.DepartureDate,
        row.DurationDays,
        row.DurationNights,
        Math.Max(0, row.Capacity - row.ReservedSeats),
        row.AdultPrice,
        row.DepartureDate.DayNumber - today.DayNumber);

    public static string? ValidRegion(string? region) => string.IsNullOrWhiteSpace(region)
        ? null
        : RegionCodes.Contains(region) ? region : throw ApiException.BadRequest("Khu vực khởi hành không hợp lệ.");

    public async Task<TourDetailDto> GetAsync(string rawId, CancellationToken ct)
    {
        var id = ResourceId.Parse(rawId, "id");
        var today = clock.Today;
        var tour = await repository.FindPublishedAsync(id, today, ct)
            ?? throw ApiException.NotFound("Tour không tồn tại hoặc đã ngừng mở bán.");
        var itinerary = await repository.ListItineraryAsync(id, ct);
        var departures = await repository.ListUpcomingDeparturesAsync(id, today, ct);
        var images = await repository.ListImagesAsync(id, ct);
        var inclusions = await repository.ListInclusionsAsync(id, ct);
        var destination = await repository.FindDestinationPointAsync(id, ct);
        var fares = await FaresAsync(departures, today, ct);
        return new TourDetailDto(tour, itinerary, departures.Select(row => ToDto(row, today) with
            {
                Fares = fares.GetValueOrDefault(row.Id),
            }).ToList(),
            ToImages(images), ToInclusions(inclusions),
            options.Value.HoldMinutesFor(ServiceType.Tour), destination);
    }

    /// <summary>
    /// Cover first. Only absolute https URLs leave the API: the page renders them directly, so a typo or an
    /// http/relative path in the table must not become a broken or mixed-content image.
    /// </summary>
    public static IReadOnlyList<TourImageDto> ToImages(IEnumerable<TourImageRow> rows) => rows
        .OrderBy(row => row.SortOrder)
        .Where(row => Uri.TryCreate(row.Url.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
        .Select(row => new TourImageDto(row.Url.Trim(), string.IsNullOrWhiteSpace(row.Alt) ? null : row.Alt.Trim()))
        .ToList();

    public static TourInclusionsDto ToInclusions(IReadOnlyList<TourInclusionRow> rows)
    {
        static List<string> Pick(IEnumerable<TourInclusionRow> lines, bool included) => lines
            .Where(line => line.IsIncluded == included && !string.IsNullOrWhiteSpace(line.Description))
            .Select(line => line.Description.Trim())
            .ToList();
        return new TourInclusionsDto(Pick(rows, true), Pick(rows, false));
    }

    /// <summary>The open classes of each bookable departure, when seats are sold by class.</summary>
    private async Task<Dictionary<string, IReadOnlyList<DepartureFareDto>>> FaresAsync(
        IReadOnlyList<TourDepartureRow> rows, DateOnly today, CancellationToken ct)
    {
        if (revenue?.Value is not { FareClassesEnabled: true } settings || fareClasses is null) return [];
        var bookable = rows.Where(row => IsBookable(row, today))
            .Select(row => (Row: row, Id: ResourceId.Parse(row.Id, "id"))).ToList();
        var classes = await fareClasses.ListAsync(bookable.Select(b => b.Id).ToList(), ct);
        return bookable.Where(b => classes.ContainsKey(b.Id))
            .ToDictionary(b => b.Row.Id, b => Fares(b.Row, classes[b.Id], settings, today));
    }

    public static IReadOnlyList<DepartureFareDto> Fares(TourDepartureRow row,
        IReadOnlyList<DepartureFareClass> classes, RevenueManagementOptions settings, DateOnly today)
    {
        var seatsLeft = Math.Max(0, row.Capacity - row.ReservedSeats);
        return classes.Where(c => FareClassRules.IsBeforeDeadline(c, row.DepartureDate, today)).Select(c =>
        {
            var fares = FareClassRules.Fares(row.AdultPrice, row.ChildPrice, row.InfantPrice, c.PriceRatio);
            return new DepartureFareDto(c.Code, settings.NameOf(c.Code), fares.Adult, fares.Child,
                FareClassRules.LastPurchaseDate(c, row.DepartureDate),
                FareClassRules.SeatsAvailable(c, seatsLeft, row.DepartureDate, today));
        }).ToList();
    }

    public static bool IsBookable(TourDepartureRow row, DateOnly today) =>
        DepartureSales.IsOnSale(row.Status, row.DepartureDate, row.SalesCloseDays, today)
        && row.ReservedSeats < row.Capacity;

    private static TourDepartureDto ToDto(TourDepartureRow row, DateOnly today) => new(
        row.Id,
        row.DepartureFrom,
        row.DepartureDate,
        row.ReturnDate,
        row.Capacity,
        Math.Max(0, row.Capacity - row.ReservedSeats),
        row.AdultPrice,
        row.ChildPrice,
        row.Status,
        IsBookable(row, today),
        row.InfantPrice,
        row.IsNonRefundable,
        row.DeparturePoint,
        row.MinGuests,
        DepartureSales.IsOnSale(row.Status, row.DepartureDate, row.SalesCloseDays, today)
            ? DepartureSales.LastBookingDate(row.DepartureDate, row.SalesCloseDays) : null);
}
