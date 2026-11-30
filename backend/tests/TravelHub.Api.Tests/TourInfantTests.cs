using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Cart;

namespace TravelHub.Api.Tests;

/// <summary>Giá em bé (migration 018): under 2 on the departure date, no seat, at most one per adult.</summary>
public sealed class TourInfantTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);
    private static readonly DateOnly Departure = new(2026, 12, 20);

    private static PassengerInput Adult() => new("Nguyễn Văn An", PassengerType.Adult, null);
    private static PassengerInput Infant(DateOnly? born) => new("Nguyễn Bé Na", PassengerType.Infant, born);

    private static ValidTourRequest Tour(int adults, int infants, params PassengerInput[] passengers) =>
        BookingRequestValidator.Tour(new CreateTourBookingRequest("12", adults, 0, passengers, infants));

    [Fact]
    public void Booking_accepts_one_infant_per_adult_with_a_birth_date()
    {
        var tour = Tour(1, 1, Adult(), Infant(new DateOnly(2025, 6, 1)));

        Assert.Equal(1, tour.Infants);
        BookingRequestValidator.TourInfants(tour, 500_000m, Departure, Today);
    }

    [Fact]
    public void Booking_rejects_more_infants_than_adults_and_missing_birth_dates()
    {
        var error = Assert.Throws<ApiValidationException>(() =>
            Tour(1, 2, Adult(), Infant(null), Infant(new DateOnly(2025, 1, 1))));

        Assert.Contains("infantCount", error.Errors.Keys);
        Assert.Contains("passengers[1].birthDate", error.Errors.Keys);
    }

    [Theory]
    [InlineData("2024-12-20")] // turns 2 on the departure day: no longer an infant
    [InlineData("2023-05-01")]
    [InlineData("2026-12-01")] // born after today
    public void Booking_rejects_infants_outside_the_age_rule(string born)
    {
        var tour = Tour(1, 1, Adult(), Infant(DateOnly.Parse(born)));

        var error = Assert.Throws<ApiValidationException>(() =>
            BookingRequestValidator.TourInfants(tour, 500_000m, Departure, Today));
        Assert.Contains("passengers[1].birthDate", error.Errors.Keys);
    }

    [Fact]
    public void Booking_rejects_infants_on_a_departure_without_an_infant_fare()
    {
        var tour = Tour(1, 1, Adult(), Infant(new DateOnly(2025, 6, 1)));

        var error = Assert.Throws<ApiValidationException>(() =>
            BookingRequestValidator.TourInfants(tour, null, Departure, Today));
        Assert.Contains("infantCount", error.Errors.Keys);
    }

    [Fact]
    public void Flights_still_refuse_infant_passengers()
    {
        var error = Assert.Throws<ApiValidationException>(() => BookingRequestValidator.Flight(
            new CreateFlightBookingRequest("5", [Adult(), Infant(new DateOnly(2025, 6, 1))])));

        Assert.Contains("passengers[1].passengerType", error.Errors.Keys);
    }

    [Fact]
    public void Infants_are_priced_but_take_no_seat()
    {
        var quote = BookingPricing.ForTour(3_000_000m, 2_000_000m, adults: 2, children: 1,
            infantPrice: 300_000m, infants: 2);

        Assert.Equal(2 * 3_000_000m + 2_000_000m + 2 * 300_000m, quote.Total);
        Assert.Equal(3, quote.Quantity); // booking_items.quantity = seats released when the hold ends
        Assert.Equal("Em bé", quote.Lines[^1].Label);
    }

    [Fact]
    public void Departure_infant_fare_is_optional_but_not_above_the_adult_fare()
    {
        var errors = new ValidationErrors();
        DepartureRules.Terms(new DepartureTermsInput("3", "1", 20, 10, 1_000_000m, null, 1_200_000m), errors);
        Assert.Equal(["infantPrice"], Assert.Throws<ApiValidationException>(errors.ThrowIfAny).Errors.Keys);

        var ok = new ValidationErrors();
        var terms = DepartureRules.Terms(new DepartureTermsInput("3", "1", 20, 10, 1_000_000m, null, 0m), ok);
        Assert.False(ok.HasErrors);
        Assert.Equal(0m, terms.InfantPrice);
    }

    private static CartDepartureRow CartDeparture(decimal? infantPrice) =>
        new("100", "1", "TOUR001", "Đà Nẵng", "published", "Đà Nẵng", null, null, "TP. Hồ Chí Minh",
            Today.AddDays(10), Today.AddDays(13), 20, 0, 4_000_000m, null, "open", infantPrice);

    [Fact]
    public void Cart_line_with_infants_is_unavailable_once_the_departure_stops_selling_infants()
    {
        var choice = new CartChoice(100, 1, 0, 1);

        Assert.Equal(CartItemStatus.Unavailable,
            CartRules.Status(CartDeparture(null), choice, 4_000_000m, null, Today, 400_000m));
        Assert.Equal(4_000_000m, CartRules.Subtotal(CartDeparture(null), choice));
    }

    [Fact]
    public void Cart_flags_a_changed_infant_fare_and_prices_infants()
    {
        var choice = new CartChoice(100, 1, 0, 1);

        Assert.Equal(CartItemStatus.PriceChanged,
            CartRules.Status(CartDeparture(500_000m), choice, 4_000_000m, null, Today, 400_000m));
        Assert.Equal(CartItemStatus.Ok,
            CartRules.Status(CartDeparture(500_000m), choice, 4_000_000m, null, Today, 500_000m));
        Assert.Equal(4_500_000m, CartRules.Subtotal(CartDeparture(500_000m), choice));
    }

    [Fact]
    public void Cart_refuses_more_infants_than_adults_and_drops_such_guest_lines()
    {
        var error = Assert.Throws<ApiValidationException>(() => CartRules.Validate("100", 1, 0, 2));
        Assert.Contains("infantCount", error.Errors.Keys);

        var lines = CartRules.GuestLines(new GuestCartRequest([
            new GuestCartItem("100", 1, 0, null, null, null, InfantCount: 2),
            new GuestCartItem("200", 2, 0, null, null, null)]), new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal([200UL], lines.Select(line => line.Choice.DepartureId));
        Assert.Equal(0, lines[0].Choice.InfantCount); // old browser lines have no infant fields
    }
}
