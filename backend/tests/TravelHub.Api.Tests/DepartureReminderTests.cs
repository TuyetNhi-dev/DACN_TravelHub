using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Tests;

public sealed class DepartureReminderTests
{
    private const string BaseUrl = "https://saihanh.example/";
    private const string SecretNote = "Dị ứng hải sản nặng";
    private static readonly BookingCustomerDto Customer = new("42", "Nguyễn An", "an@example.com", null);

    private static BookingDetailDto Booking() => new(
        "7", "SH261201ABC", ServiceType.Tour, "confirmed", "confirmed", "Đà Lạt 3N2Đ", null,
        new DateOnly(2026, 12, 20), null, 3_980_000m, 0m, 3_980_000m, null, null,
        new DateTime(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc), null,
        new DateTime(2026, 12, 1, 3, 5, 0, DateTimeKind.Utc),
        [], [new PassengerDto("A", "adult", null, SecretNote), new PassengerDto("B", "adult", null)], Customer, false,
        false);

    [Fact]
    public void Due_dates_run_from_tomorrow_to_the_configured_day_so_missed_days_are_caught_up()
    {
        var today = new DateOnly(2026, 12, 13);
        Assert.Equal((new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 15)),
            DepartureReminderRules.DueDates(today, 2));
        Assert.Equal((new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 14)),
            DepartureReminderRules.DueDates(today, 0));
    }

    [Fact]
    public void Claim_time_is_cut_to_microseconds_like_the_datetime6_column()
    {
        var now = new DateTime(2026, 12, 13, 4, 5, 6, DateTimeKind.Utc).AddTicks(1_234_567);
        var claimed = DepartureReminderRules.ClaimTime(now);
        Assert.Equal(0, claimed.Ticks % TimeSpan.TicksPerMicrosecond);
        Assert.True(now - claimed < TimeSpan.FromTicks(TimeSpan.TicksPerMicrosecond));
    }

    [Fact]
    public void Reminder_gives_meeting_place_and_time_documents_hotline_and_ticket_but_no_passenger_note()
    {
        var trip = new ReminderTrip(new DateOnly(2026, 12, 20), "TP. Hồ Chí Minh", "Nhà văn hóa Thanh Niên",
            new TimeOnly(5, 30));
        var mail = BookingEmail.BuildDepartureReminder(Booking(), Customer, trip, BaseUrl);

        Assert.Equal("an@example.com", mail.ToAddress);
        Assert.Contains("20/12/2026", mail.Subject);
        Assert.Contains("Điểm tập trung: Nhà văn hóa Thanh Niên", mail.TextBody);
        Assert.Contains("Giờ tập trung: 05:30 ngày 20/12/2026", mail.TextBody);
        Assert.Contains("căn cước công dân hoặc hộ chiếu", mail.TextBody);
        Assert.Contains("Hotline: 0123 456 789", mail.TextBody);
        Assert.Contains("https://saihanh.example/don-hang/7/ve", mail.TextBody);
        Assert.DoesNotContain(SecretNote, mail.TextBody + mail.HtmlBody + mail.Subject);
    }

    [Fact]
    public void Without_a_meeting_point_the_reminder_says_staff_will_call_and_skips_the_time()
    {
        var trip = new ReminderTrip(new DateOnly(2026, 12, 20), "Hà Nội", null, null);
        var mail = BookingEmail.BuildDepartureReminder(Booking(), Customer, trip, BaseUrl);

        Assert.Contains("Điểm tập trung: Nhân viên sẽ liên hệ báo điểm đón", mail.TextBody);
        Assert.DoesNotContain("Giờ tập trung", mail.TextBody);
    }

    [Fact]
    public void Meeting_point_is_one_line_up_to_255_characters_and_the_time_is_hh_mm()
    {
        var errors = new ValidationErrors();
        var plan = DepartureRules.Meeting("  Cổng chính\n công viên  ", "05:30", errors);
        Assert.Equal(("Cổng chính công viên", new TimeOnly(5, 30)), (plan.Point, plan.Time));
        Assert.Equal(new MeetingPlan(null, null), DepartureRules.Meeting(" ", "", errors));
        Assert.False(errors.HasErrors);

        DepartureRules.Meeting(new string('a', 256), "5h30", errors);
        var failure = Assert.Throws<ApiValidationException>(errors.ThrowIfAny);
        Assert.Contains("meetingPoint", failure.Errors.Keys);
        Assert.Contains("meetingTime", failure.Errors.Keys);
    }

    [Fact]
    public void Reminders_are_off_unless_turned_on()
    {
        Assert.False(new BookingOptions().ReminderEnabled);
        var appsettings = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "appsettings.json"));
        Assert.Contains("\"ReminderEnabled\": false", appsettings);
    }

    [Fact]
    public async Task Switched_off_the_job_stops_at_once_without_opening_a_scope()
    {
        var scopes = new CountingScopes();
        using var job = new DepartureReminderJob(scopes, Options.Create(new BookingOptions { ReminderEnabled = false }),
            NullLogger<DepartureReminderJob>.Instance);

        await job.StartAsync(CancellationToken.None);
        await job.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(job.ExecuteTask.IsCompletedSuccessfully);
        Assert.Equal(0, scopes.Created);
    }

    /// <summary>Counts scopes and then fails: a sweep that starts at all would show up here.</summary>
    private sealed class CountingScopes : IServiceScopeFactory
    {
        public int Created { get; private set; }

        public IServiceScope CreateScope()
        {
            Created++;
            throw new InvalidOperationException("The reminder job must not run while switched off.");
        }
    }
}
