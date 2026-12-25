using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Tests;

/// <summary>Changing where or when a group meets tells every paid order (sent after the change is saved).</summary>
public sealed class MeetingChangeTests
{
    private static readonly MeetingPlan Old = new("Nhà hát Lớn", new TimeOnly(5, 30));

    [Fact]
    public void Only_a_new_point_or_time_counts_as_a_change()
    {
        Assert.False(DepartureRules.MeetingChanged(Old.Point, "05:30", Old));
        Assert.True(DepartureRules.MeetingChanged(Old.Point, "05:30", Old with { Time = new TimeOnly(6, 0) }));
        Assert.True(DepartureRules.MeetingChanged(Old.Point, "05:30", Old with { Point = "Công viên 23/9" }));
        Assert.True(DepartureRules.MeetingChanged(null, null, Old));
        Assert.True(DepartureRules.MeetingChanged(Old.Point, "05:30", new MeetingPlan(null, null)));
        Assert.False(DepartureRules.MeetingChanged(null, null, new MeetingPlan(null, null)));
    }

    private static readonly BookingCustomerDto Customer = new("42", "Nguyễn An", "an@example.com", null);

    private static BookingDetailDto Tour() => new(
        "7", "SH261201TOU", ServiceType.Tour, "confirmed", "confirmed", "Đà Lạt 3N2Đ", null,
        new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 22), 3_000_000m, 0m, 3_000_000m, null, null,
        new DateTime(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc), null, null, [], [], null, false, false);

    [Fact]
    public void The_email_states_the_new_point_and_time_and_the_departure_day()
    {
        var mail = BookingEmail.BuildMeetingChanged(Tour(), Customer,
            new MeetingPlan("Công viên 23/9", new TimeOnly(6, 0)), "https://saihanh.example/");

        Assert.Contains("Thay đổi điểm/giờ tập trung", mail.Subject);
        Assert.Contains("Công viên 23/9", mail.TextBody);
        Assert.Contains("06:00", mail.TextBody);
        Assert.Contains("20/12/2026", mail.TextBody);
    }

    [Fact]
    public void A_cleared_point_says_staff_will_call()
    {
        var mail = BookingEmail.BuildMeetingChanged(Tour(), Customer, new MeetingPlan(null, null),
            "https://saihanh.example/");
        Assert.Contains("Nhân viên sẽ liên hệ", mail.TextBody);
    }
}
