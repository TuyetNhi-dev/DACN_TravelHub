using TravelHub.Api.Configuration;

namespace TravelHub.Api.Features.Tours;

public sealed record TourSummaryDto(
    string Id,
    string Code,
    string Title,
    string Destination,
    string? DepartureFrom,
    int DurationDays,
    int DurationNights,
    string? Transport,
    decimal BasePrice,
    string? Description,
    IReadOnlyList<DateOnly> UpcomingDepartureDates,
    /// <summary>Region codes (NORTH, CENTRAL, SOUTH) of the branches running its open future departures.</summary>
    IReadOnlyList<string> DepartureRegions);

/// <summary>One option of the /tours destination filter: a place with at least one published tour.</summary>
public sealed record TourDestinationDto(string Id, string Name, int TourCount);

/// <summary>One day of the /tours date filter: how many tours (matching the other filters) leave that day.</summary>
public sealed record TourDayCountDto(DateOnly Date, int TourCount);

/// <summary>One tour in the search box suggestions: enough to recognise it and open its page.</summary>
public sealed record TourSuggestionDto(string Id, string Code, string Title, string Destination, decimal BasePrice);

/// <summary>GET /api/tours/suggest: destinations (open the filtered list) and tours (open the tour page).</summary>
public sealed record TourSuggestionsDto(IReadOnlyList<TourDestinationDto> Destinations,
    IReadOnlyList<TourSuggestionDto> Tours)
{
    public static readonly TourSuggestionsDto Empty = new([], []);
}

public sealed record ItineraryDayDto(int DayNumber, string Title, string? Description);

/// <summary>A public place (city, landmark) on the tour map: locations.latitude/longitude.</summary>
public sealed record MapPointDto(string Name, decimal Latitude, decimal Longitude)
{
    /// <summary>Null unless both coordinates are set (migration 023 left them nullable).</summary>
    public static MapPointDto? From(string name, decimal? latitude, decimal? longitude) =>
        latitude is { } lat && longitude is { } lon ? new MapPointDto(name, lat, lon) : null;
}

public sealed record TourDepartureDto(
    string Id,
    string DepartureFrom,
    DateOnly DepartureDate,
    DateOnly ReturnDate,
    int Capacity,
    int AvailableSeats,
    decimal AdultPrice,
    decimal? ChildPrice,
    string Status,
    bool IsBookable,
    /// <summary>Null when this departure takes no infants.</summary>
    decimal? InfantPrice,
    /// <summary>Promotional departure: cancelling refunds nothing (migration 019).</summary>
    bool IsNonRefundable,
    /// <summary>Where this departure leaves from, for the route map; null without coordinates.</summary>
    MapPointDto? DeparturePoint = null,
    /// <summary>Guests needed for the trip to run (tour_departures.min_guests); the page shows it while open.</summary>
    int MinGuests = 0,
    /// <summary>"Nhận khách đến hết ngày …" (DepartureSales.LastBookingDate); null when not on sale.</summary>
    DateOnly? LastBookingDate = null,
    /// <summary>Fare classes still before their last purchase day, dearest first; null when seats are not sold by
    /// class here. The page shows the cheapest one whose <see cref="DepartureFareDto.SeatsAvailable"/> fits.</summary>
    IReadOnlyList<DepartureFareDto>? Fares = null);

/// <param name="SeatsAvailable">Guests this class can still take in one order (0 = closed by its limit).</param>
/// <param name="LastPurchaseDate">Null when the class sells until the departure's cut-off.</param>
public sealed record DepartureFareDto(string Code, string Name, decimal AdultPrice, decimal? ChildPrice,
    DateOnly? LastPurchaseDate, int SeatsAvailable);

/// <summary>
/// One bookable departure leaving soon (home "Sắp khởi hành"). Seats and price are this departure's own values
/// at request time; <see cref="DaysUntilDeparture"/> counts from today in Vietnam, so the client clock never matters.
/// </summary>
public sealed record UpcomingDepartureDto(
    string DepartureId,
    string TourId,
    string TourCode,
    string TourTitle,
    string Destination,
    string DepartureFrom,
    DateOnly DepartureDate,
    int DurationDays,
    int DurationNights,
    int AvailableSeats,
    decimal AdultPrice,
    int DaysUntilDeparture);

/// <summary>Raw row behind <see cref="UpcomingDepartureDto"/>; the service derives seats and day count.</summary>
public sealed record UpcomingDepartureRow(
    string DepartureId,
    string TourId,
    string TourCode,
    string TourTitle,
    string Destination,
    string DepartureFrom,
    DateOnly DepartureDate,
    int DurationDays,
    int DurationNights,
    int Capacity,
    int ReservedSeats,
    decimal AdultPrice);

/// <summary>A tour photo; the first one of <see cref="TourDetailDto.Images"/> is the cover.</summary>
public sealed record TourImageDto(string Url, string? Alt);

/// <summary>"Giá tour bao gồm" and "Không bao gồm" lines, each in display order.</summary>
public sealed record TourInclusionsDto(IReadOnlyList<string> Included, IReadOnlyList<string> Excluded);

public sealed record TourDetailDto(
    TourSummaryDto Tour,
    IReadOnlyList<ItineraryDayDto> Itinerary,
    IReadOnlyList<TourDepartureDto> Departures,
    IReadOnlyList<TourImageDto> Images,
    TourInclusionsDto Inclusions,
    /// <summary>Minutes a "Giữ chỗ" order holds its seats for payment (Booking:TourHoldMinutes).</summary>
    int HoldMinutes = BookingOptions.DefaultTourHoldMinutes,
    /// <summary>The destination on the tour map; null without coordinates (the page then hides the map).</summary>
    MapPointDto? DestinationPoint = null);

/// <summary>Raw tour_images row.</summary>
public sealed record TourImageRow(string Url, string? Alt, int SortOrder);

/// <summary>Raw tour_inclusions row.</summary>
public sealed record TourInclusionRow(string Description, bool IsIncluded);

/// <summary>Raw departure row; bookability is a business rule decided by the service.</summary>
public sealed record TourDepartureRow(
    string Id,
    string DepartureFrom,
    DateOnly DepartureDate,
    DateOnly ReturnDate,
    int Capacity,
    int ReservedSeats,
    decimal AdultPrice,
    decimal? ChildPrice,
    string Status,
    decimal? InfantPrice = null,
    bool IsNonRefundable = false,
    MapPointDto? DeparturePoint = null,
    int MinGuests = 0,
    int SalesCloseDays = DepartureSales.DefaultCloseDays);

/// <summary>tour_departures.status (migration 015): the one list for the catalogue, bookings and admin.</summary>
public static class DepartureStatus
{
    public const string Open = "open";
    public const string Closed = "closed";
    public const string Guaranteed = "guaranteed";
    public const string InProgress = "in_progress";
    public const string Completed = "completed";
    public const string Cancelled = "cancelled";

    public static readonly IReadOnlySet<string> All =
        new HashSet<string> { Open, Closed, Guaranteed, InProgress, Completed, Cancelled };

    /// <summary>
    /// Departures customers can still book: open, and guaranteed ("Đảm bảo khởi hành": the trip will run, seats are
    /// still sold). Closed ("Chốt danh sách / Ngừng bán") takes nobody else. SQL filters use
    /// <see cref="SellableSql"/> with the same two values.
    /// </summary>
    public static readonly IReadOnlySet<string> Sellable = new HashSet<string> { Open, Guaranteed };

    public const string SellableSql = "('open', 'guaranteed')";

    public static bool IsSellable(string status) => Sellable.Contains(status);

    /// <summary>Statuses whose terms (seats, prices, meeting point) staff may still change.</summary>
    public static readonly IReadOnlySet<string> Editable = new HashSet<string> { Open, Closed, Guaranteed };

    /// <summary>Allowed next states; completed and cancelled are final.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> Next =
        new Dictionary<string, IReadOnlySet<string>>
        {
            [Open] = new HashSet<string> { Closed, Guaranteed, Cancelled },
            // Closing the list is the last step before the trip, so a closed departure may start.
            [Closed] = new HashSet<string> { Open, Guaranteed, InProgress, Cancelled },
            [Guaranteed] = new HashSet<string> { Closed, InProgress, Cancelled },
            [InProgress] = new HashSet<string> { Completed },
            [Completed] = new HashSet<string>(),
            [Cancelled] = new HashSet<string>(),
        };
}

/// <summary>Seats left on one bookable departure, keyed by tour (API id form).</summary>
public sealed record DepartureSeatsRow(string TourId, DateOnly DepartureDate, int SeatsLeft);
