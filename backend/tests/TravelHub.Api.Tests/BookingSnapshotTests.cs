using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Tests;

public sealed class BookingSnapshotTests
{
    private static readonly TourPricingRow Tour = new("Hạ Long 2 ngày", "SEA001", 1, "Hà Nội",
        new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 11), 2_000_000m, null, null, NonRefundable: false);
    private static readonly PriceQuote Quote = new([], 2_000_000m, 1, 2_000_000m);

    [Fact]
    public void Tour_terms_describe_the_hold_and_confirmation_on_payment()
    {
        var terms = BookingSnapshots.Tour(Tour, Quote, TimeSpan.FromMinutes(10)).Terms;

        Assert.Contains("giữ trong 10 phút", terms);
        Assert.Contains("xác nhận ngay khi thanh toán thành công", terms);
        // The old text promised a staff call that never happens for tours.
        Assert.DoesNotContain("liên hệ", terms);
    }

    [Fact]
    public void Tour_terms_follow_the_configured_hold()
    {
        Assert.Contains("giữ trong 15 phút", BookingSnapshots.Tour(Tour, Quote, TimeSpan.FromMinutes(15)).Terms);
    }

    [Fact]
    public void Non_refundable_tours_keep_their_extra_term()
    {
        var terms = BookingSnapshots.Tour(Tour with { NonRefundable = true }, Quote, TimeSpan.FromMinutes(10)).Terms;
        Assert.Contains("không được hoàn tiền", terms);
    }
}
