using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Hotels;

/// <summary>Query string of GET /api/hotels. Every filter is optional; none at all keeps the old response.</summary>
public sealed record HotelSearchQuery(string? Q, DateOnly? CheckIn, DateOnly? CheckOut, int? Guests, int? Rooms,
    decimal? MaxPrice, int? Stars, string? Sort, int? Page, int? PageSize);

/// <summary>Query string of GET /api/hotels/{id}: the stay that room prices cover. All optional.</summary>
public sealed record HotelStayQuery(DateOnly? CheckIn, DateOnly? CheckOut, int? Guests, int? Rooms);

public enum HotelSort { Default, PriceAscending, PriceDescending, Stars }

/// <summary>
/// The nights and party a price must cover. Without a stay the window is today for one guest, which is the
/// reference price shown before; with a stay the same rule as booking applies (offer valid from check-in to the
/// last night, room types times rooms hold every guest).
/// </summary>
public sealed record HotelStayWindow(DateOnly From, DateOnly LastNight, int Guests, int Rooms)
{
    public static HotelStayWindow Today(DateOnly today) => new(today, today, 1, 1);
}

/// <summary>
/// A validated hotel search. <see cref="Text"/> is SearchText; <see cref="HasStay"/> hides unpriced hotels.
/// </summary>
public sealed record HotelSearch(string? Text, HotelStayWindow Window, bool HasStay, decimal? MaxPrice, int? Stars,
    HotelSort Sort);

/// <summary>Pure rules of the public hotel search, unit-tested without a database.</summary>
public static class HotelSearchRules
{
    public const int MaxGuests = 40;

    private static readonly Dictionary<string, HotelSort> Sorts = new()
    {
        ["price_asc"] = HotelSort.PriceAscending, ["price_desc"] = HotelSort.PriceDescending,
        ["stars"] = HotelSort.Stars,
    };

    public static HotelSearch Parse(HotelSearchQuery query, DateOnly today)
    {
        var errors = new ValidationErrors();
        var text = string.IsNullOrWhiteSpace(query.Q) ? null : query.Q.Trim();
        errors.AddIf(text?.Length > TourSearchRules.MaxQueryLength, "q",
            $"Từ khóa tối đa {TourSearchRules.MaxQueryLength} ký tự.");
        var stay = new HotelStayQuery(query.CheckIn, query.CheckOut, query.Guests, query.Rooms);
        var window = ParseStay(stay, today, errors);
        errors.AddIf(query.MaxPrice < 0, "maxPrice", "Giá tối đa không hợp lệ.");
        errors.AddIf(query.Stars is < 1 or > 5, "stars", "Hạng sao từ 1 đến 5.");
        var sort = HotelSort.Default;
        if (!string.IsNullOrWhiteSpace(query.Sort) && !Sorts.TryGetValue(query.Sort.Trim(), out sort))
            errors.Add("sort", "Cách sắp xếp không hợp lệ.");
        errors.ThrowIfAny();
        return new HotelSearch(text is null ? null : SearchText.Normalize(text), window ?? HotelStayWindow.Today(today),
            window is not null, query.MaxPrice, query.Stars, sort);
    }

    /// <summary>The stay a hotel page prices its rooms for; without one, today (as before).</summary>
    public static HotelStayWindow ParseWindow(HotelStayQuery query, DateOnly today)
    {
        var errors = new ValidationErrors();
        var window = ParseStay(query, today, errors);
        errors.ThrowIfAny();
        return window ?? HotelStayWindow.Today(today);
    }

    /// <summary>Same limits as a hotel booking (BookingRequestValidator.Hotel); dates come as a pair.</summary>
    private static HotelStayWindow? ParseStay(HotelStayQuery query, DateOnly today, ValidationErrors errors)
    {
        if (query is { CheckIn: null, CheckOut: null, Guests: null, Rooms: null }) return null;
        if (query is not { CheckIn: { } checkIn, CheckOut: { } checkOut })
        {
            errors.Add("checkIn", "Vui lòng chọn cả ngày nhận và ngày trả phòng.");
            return null;
        }
        var rooms = query.Rooms ?? 1;
        var guests = query.Guests ?? rooms;
        errors.AddIf(checkIn < today, "checkIn", "Ngày nhận phòng phải từ hôm nay trở đi.");
        errors.AddIf(BookingPricing.Nights(checkIn, checkOut) is < 1 or > BookingLimits.MaxNights, "checkOut",
            $"Ngày trả phòng phải sau ngày nhận phòng, tối đa {BookingLimits.MaxNights} đêm.");
        errors.AddIf(rooms is < 1 or > BookingLimits.MaxRooms, "rooms", $"Số phòng từ 1 đến {BookingLimits.MaxRooms}.");
        errors.AddIf(guests < rooms || guests > MaxGuests, "guests",
            $"Mỗi phòng cần ít nhất một khách, tối đa {MaxGuests} khách.");
        return new HotelStayWindow(checkIn, checkOut.AddDays(-1), guests, rooms);
    }
}
