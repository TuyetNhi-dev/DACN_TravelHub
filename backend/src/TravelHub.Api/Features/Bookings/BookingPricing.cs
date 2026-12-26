namespace TravelHub.Api.Features.Bookings;

public sealed record PriceQuote(IReadOnlyList<PriceLineDto> Lines, decimal Total, int Quantity, decimal UnitPrice)
{
    /// <summary>What the customer pays (bookings.total): the one rule for the order and for its quote.</summary>
    public decimal AfterDiscount(decimal discount) => Total - discount;
}

/// <summary>Server-side price calculation. Totals sent by the browser are never trusted.</summary>
public static class BookingPricing
{
    /// <remarks>
    /// Quantity counts seats (adults + children): it is stored in booking_items.quantity and is exactly what is
    /// released when the hold ends, so infants (no seat) are priced but never counted there.
    /// </remarks>
    /// <summary>Tour price-line labels; partial cancellation (6b) finds each traveller type's fare by them.</summary>
    public const string AdultLabel = "Người lớn";
    public const string ChildLabel = "Trẻ em";
    public const string InfantLabel = "Em bé";

    public static PriceQuote ForTour(decimal adultPrice, decimal? childPrice, int adults, int children,
        decimal? infantPrice = null, int infants = 0)
    {
        var lines = new List<PriceLineDto> { Line(AdultLabel, adults, adultPrice) };
        // Without a child fare on the departure, children pay the adult fare rather than an invented discount.
        if (children > 0) lines.Add(Line(ChildLabel, children, childPrice ?? adultPrice));
        // No infant fare means the departure takes no infants; callers reject that before pricing.
        if (infants > 0)
            lines.Add(Line(InfantLabel, infants, infantPrice
                ?? throw new InvalidOperationException("Infants priced on a departure without an infant fare.")));
        return new PriceQuote(lines, lines.Sum(line => line.Amount), adults + children, adultPrice);
    }

    public static PriceQuote ForHotel(decimal nightlyPrice, int nights, int rooms)
    {
        var line = new PriceLineDto($"{rooms} phòng × {nights} đêm", nights * rooms, nightlyPrice,
            nightlyPrice * nights * rooms);
        return new PriceQuote([line], line.Amount, rooms, nightlyPrice);
    }

    public static PriceQuote ForFlight(decimal farePrice, int passengers)
    {
        var line = Line("Hành khách", passengers, farePrice);
        return new PriceQuote([line], line.Amount, passengers, farePrice);
    }

    public static int Nights(DateOnly checkIn, DateOnly checkOut) => checkOut.DayNumber - checkIn.DayNumber;

    private static PriceLineDto Line(string label, int quantity, decimal unitPrice) =>
        new(label, quantity, unitPrice, unitPrice * quantity);
}
