namespace TravelHub.Api.Features.Admin.FlightDeals;

/// <summary>Filters of the flight quote list; dates are Vietnamese departure days.</summary>
public sealed record AdminFlightOfferQuery(string? OriginId, string? DestinationId, DateOnly? DepartFrom,
    DateOnly? DepartTo, string? Cabin, string? Kind, int? Page, int? PageSize);

/// <summary>A partner quote on a future flight. AllotmentSeats is set only on a deal (seats SàiHành holds).</summary>
public sealed record AdminFlightOfferDto(string Id, string Airline, string FlightNumber, string OriginCode,
    string OriginName, string DestinationCode, string DestinationName, DateTime DepartAt, DateTime ArriveAt,
    string CabinClass, decimal QuotedPrice, int? AllotmentSeats, int SoldSeats, bool IsFeatured, string Status,
    bool CanEdit);

public sealed record FlightAllotmentRequest(int? AllotmentSeats);

public sealed record FlightFeaturedRequest(bool? IsFeatured);

public sealed record FlightOfferStatusRequest(string? Status);

/// <summary>What a change is checked against, read with the row locked.</summary>
public sealed record FlightOfferState(int? AllotmentSeats, int SoldSeats, DateTime DepartAtUtc);

public sealed record FlightOfferFilter(ulong? OriginId, ulong? DestinationId, DateTime? DepartFromUtc,
    DateTime? DepartBeforeUtc, string? Cabin, string? Kind);

/// <summary>Which quotes the list shows: deals, quotes without an allotment, or both.</summary>
public static class FlightOfferKind
{
    public const string Deal = "deal";
    public const string Quote = "quote";

    public static readonly IReadOnlySet<string> All = new HashSet<string> { Deal, Quote };
}

public static class FlightOfferStatus
{
    public const string Active = "active";
    public const string Disabled = "disabled";

    /// <summary>"expired" exists in the enum but no screen sets it.</summary>
    public static readonly IReadOnlySet<string> Settable = new HashSet<string> { Active, Disabled };
}
