using Microsoft.AspNetCore.Http;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Tests;

/// <summary>Server rules behind the separate tour checkout page (/dat-tour).</summary>
public sealed class TourCheckoutRulesTests
{
    private static HttpContext SignedIn(string? phone)
    {
        var context = new DefaultHttpContext();
        context.Items[typeof(Account)] = new Account(
            new AuthUserDto("30", "Khách Demo", "demo@saihanh.example", phone, []), "hash", null,
            AccountStatus.Active);
        return context;
    }

    [Fact]
    public void An_account_without_a_phone_books_a_tour_when_the_order_brings_its_own_contact()
    {
        Assert.Equal(30UL, SignedIn(null).GetRequiredContactUserId(orderHasContact: true));
        Assert.Equal(30UL, SignedIn("0901234567").GetRequiredContactUserId());
        var error = Assert.Throws<ApiException>(() => SignedIn(null).GetRequiredContactUserId());
        Assert.Equal(StatusCodes.Status400BadRequest, error.StatusCode);
    }

    [Fact]
    public void A_quote_checks_the_departure_and_head_count_like_the_order()
    {
        var quote = BookingRequestValidator.TourQuote(new TourQuoteRequest("240", 2, 1, 1));
        Assert.Equal((240UL, 2, 1, 1), (quote.DepartureId, quote.Adults, quote.Children, quote.Infants));
        Assert.Throws<ApiValidationException>(() => BookingRequestValidator.TourQuote(new TourQuoteRequest("x", 1, 0)));
        Assert.Throws<ApiValidationException>(() => BookingRequestValidator.TourQuote(new TourQuoteRequest("1", 0, 2)));
        Assert.Throws<ApiValidationException>(() =>
            BookingRequestValidator.TourQuote(new TourQuoteRequest("1", 1, 0, InfantCount: 2)));
        Assert.Throws<ApiValidationException>(() =>
            BookingRequestValidator.TourQuote(new TourQuoteRequest("1", 15, 6)));
    }
}
