namespace TravelHub.Api.Features.Admin.Hotels;

public sealed record AdminHotelQuery(string? Query, string? Status, int? Page, int? PageSize);

public sealed record AdminHotelSummaryDto(string Id, string Name, string LocationName, int? StarRating,
    string Status, int RoomTypeCount, decimal? LowestNightlyPrice);

/// <summary>A contract price for one room type over a date range; the API never states room availability.</summary>
public sealed record AdminHotelOfferDto(string Id, DateOnly ValidFrom, DateOnly ValidTo, decimal NightlyPrice,
    string? Terms, bool IsNonRefundable, string Status);

public sealed record AdminRoomTypeDto(string Id, string Name, int MaxGuests, string? Description,
    IReadOnlyList<AdminHotelOfferDto> Offers);

public sealed record AdminHotelDetailDto(string Id, string Name, string LocationId, string? Address,
    string? Description, int? StarRating, string Status, IReadOnlyList<AdminRoomTypeDto> RoomTypes, bool CanEdit);

public sealed record SaveHotelRequest(string? Name, string? LocationId, string? Address, string? Description,
    int? StarRating, string? Status);

public sealed record SaveRoomTypeRequest(string? Name, int? MaxGuests, string? Description);

public sealed record SaveHotelOfferRequest(DateOnly? ValidFrom, DateOnly? ValidTo, decimal? NightlyPrice,
    string? Terms, bool? IsNonRefundable, string? Status);

/// <summary>Validated forms: ids parsed, text trimmed.</summary>
public sealed record ValidHotel(string Name, ulong LocationId, string? Address, string? Description,
    int? StarRating, string Status);

public sealed record ValidRoomType(string Name, int MaxGuests, string? Description);

public sealed record ValidHotelOffer(DateOnly ValidFrom, DateOnly ValidTo, decimal NightlyPrice, string? Terms,
    bool IsNonRefundable, string Status);

/// <summary>The dates of an offer already stored, compared with a new or edited one.</summary>
public sealed record OfferRange(ulong Id, DateOnly ValidFrom, DateOnly ValidTo);

public static class AdminHotelStatus
{
    public const string Active = "active";
    public const string Inactive = "inactive";

    public static readonly IReadOnlySet<string> All = new HashSet<string> { Active, Inactive };
}

public static class HotelOfferStatus
{
    public const string Active = "active";
    public const string Disabled = "disabled";

    /// <summary>
    /// What staff may set: a price is switched off instead of deleted, as orders reference it. The enum's third
    /// value, expired, is written by no code and only shows when old rows hold it.
    /// </summary>
    public static readonly IReadOnlySet<string> Settable = new HashSet<string> { Active, Disabled };
}
