using System.Globalization;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.RevenueManagement;

namespace TravelHub.Api.Features.Bookings;

/// <summary>The class an order gets, as the quote and the confirmation show it.</summary>
public sealed record TourFareDto(string Code, string Name, DateOnly? LastPurchaseDate);

/// <summary>
/// Selling a tour by fare class (RevenueManagement:FareClassesEnabled): the cheapest class open for the party under
/// the nested limits, its fares, and the 409 when it differs from the class the customer last saw.
/// </summary>
public static class TourFares
{
    public const string ChangedCode = "fare_class_changed";

    /// <summary>Null when classes are off or the departure has none (a non-refundable date, say): the single
    /// standard fare applies, exactly as before.</summary>
    public static async Task<DepartureFareClass?> ChooseAsync(BookingWriteSession session,
        RevenueManagementOptions? settings, ulong departureId, int seats, DateOnly today, bool forUpdate,
        CancellationToken ct)
    {
        if (settings?.FareClassesEnabled != true) return null;
        var departure = await session.ReadDepartureSeatsAsync(departureId, forUpdate, ct);
        if (departure is null) return null;
        var classes = (await session.ReadFareClassesAsync([departureId], ct)).GetValueOrDefault(departureId);
        return classes is null ? null
            : FareClassRules.Choose(classes, departure.SeatsLeft, seats, departure.DepartureDate, today);
    }

    public static TourPricingRow Apply(TourPricingRow pricing, DepartureFareClass? fare)
    {
        if (fare is null) return pricing;
        var fares = FareClassRules.Fares(pricing.AdultPrice, pricing.ChildPrice, pricing.InfantPrice, fare.PriceRatio);
        return pricing with { AdultPrice = fares.Adult, ChildPrice = fares.Child };
    }

    public static TourFareDto? Describe(DepartureFareClass? fare, RevenueManagementOptions? settings,
        DateOnly departureDate) =>
        fare is null || settings is null ? null
            : new TourFareDto(fare.Code, settings.NameOf(fare.Code),
                FareClassRules.LastPurchaseDate(fare, departureDate));

    /// <summary>The customer confirmed another class (it closed meanwhile, or a cheaper one opened): 409 with the
    /// new class and fares, and nothing is held.</summary>
    public static void EnsureExpected(string? expected, DepartureFareClass? fare, TourPricingRow priced,
        PriceQuote quote, RevenueManagementOptions? settings)
    {
        var code = fare?.Code ?? FareClassCodes.Standard;
        if (expected is null || settings?.FareClassesEnabled != true || expected == code) return;
        var name = settings.NameOf(code);
        throw new ApiException(StatusCodes.Status409Conflict,
            $"Giá vừa thay đổi: hạng {name}, tạm tính {Money(quote.Total)}. Vui lòng xác nhận lại giá mới.",
            ChangedCode)
        {
            Extensions = new Dictionary<string, object?>
            {
                ["fareClass"] = code, ["fareClassName"] = name, ["adultPrice"] = priced.AdultPrice,
                ["childPrice"] = priced.ChildPrice ?? priced.AdultPrice, ["subtotal"] = quote.Total,
            },
        };
    }

    private static string Money(decimal amount) =>
        amount.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " ₫";
}
