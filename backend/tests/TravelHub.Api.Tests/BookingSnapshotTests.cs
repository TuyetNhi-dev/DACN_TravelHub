using System.Text.Json;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Tests;

public sealed class BookingSnapshotTests
{
    private static readonly TourPricingRow Tour = new("Hạ Long 2 ngày", "SEA001", 1, "Hà Nội",
        new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 11), 2_000_000m, null, null, NonRefundable: false);
    private static readonly PriceQuote Quote = new([], 2_000_000m, 1, 2_000_000m);

    [Fact]
    public void Tour_terms_describe_the_hold_and_confirmation_on_payment()
    {
        var terms = BookingSnapshots.Tour(Tour, Quote, TimeSpan.FromMinutes(10), null).Terms;

        Assert.Contains("giữ trong 10 phút", terms);
        Assert.Contains("xác nhận ngay khi thanh toán thành công", terms);
        // The old text promised a staff call that never happens for tours.
        Assert.DoesNotContain("liên hệ", terms);
    }

    [Fact]
    public void Tour_terms_follow_the_configured_hold()
    {
        Assert.Contains("giữ trong 15 phút",
            BookingSnapshots.Tour(Tour, Quote, TimeSpan.FromMinutes(15), null).Terms);
    }

    [Fact]
    public void Non_refundable_tours_keep_their_extra_term()
    {
        var terms = BookingSnapshots.Tour(Tour with { NonRefundable = true }, Quote, TimeSpan.FromMinutes(10),
            null).Terms;
        Assert.Contains("không được hoàn tiền", terms);
    }

    [Fact]
    public void Tour_terms_explain_the_deposit_and_the_fee_on_the_tour_value()
    {
        var deposit = new TravelHub.Api.Configuration.DepositOptions();
        var terms = BookingSnapshots.Tour(Tour, Quote, TimeSpan.FromMinutes(10), null, deposit).Terms!;
        Assert.Contains("Đặt cọc 50%", terms);
        Assert.Contains("khởi hành − 7 ngày", terms);
        Assert.Contains("tự hủy theo chính sách hủy", terms);
        Assert.Contains("Phí hủy tính trên giá trị tour", terms);
        // A promotional date takes no deposit, so its terms do not offer one.
        Assert.DoesNotContain("Đặt cọc", BookingSnapshots.Tour(Tour with { NonRefundable = true }, Quote,
            TimeSpan.FromMinutes(10), null, deposit).Terms);
    }

    private static readonly TourProgram Program = new(
        [new ItineraryDayDto(1, "Hà Nội – Hạ Long", "Lên du thuyền"),
            new ItineraryDayDto(2, "Hang Sửng Sốt", null)],
        ["Xe đưa đón", "Du thuyền 1 đêm"], ["Thuế VAT"]);

    [Fact]
    public void The_tour_program_is_frozen_into_the_order()
    {
        var snapshot = BookingSnapshots.Tour(Tour, Quote, TimeSpan.FromMinutes(10), Program);
        var json = JsonSerializer.Serialize(snapshot, BookingWriteSession.SnapshotJson);
        var read = BookingSnapshotReader.Read(json)!;

        Assert.Equal("Hà Nội – Hạ Long", read.Program!.Itinerary[0].Title);
        Assert.Equal(["Thuế VAT"], read.Program.Excluded);
    }

    [Fact]
    public void An_order_placed_before_the_program_was_saved_reads_without_one()
    {
        const string old =
            """{"title":"Hạ Long","subtitle":null,"startDate":"2027-01-10","endDate":null,"priceLines":[]}""";
        Assert.Null(BookingSnapshotReader.Read(old)!.Program);
    }

    [Fact]
    public void The_saved_program_wins_and_a_current_one_is_marked_as_such()
    {
        var saved = TourProgramDto.For(Program, current: null);
        Assert.False(saved!.IsCurrent);
        Assert.Equal(2, saved.Itinerary.Count);
        var current = TourProgramDto.For(null, Program);
        Assert.True(current!.IsCurrent);
        Assert.Null(TourProgramDto.For(null, null));
    }

    [Fact]
    public void The_reminder_email_lists_the_program_days_and_marks_a_current_program()
    {
        Assert.Equal("Ngày 1: Hà Nội – Hạ Long; Ngày 2: Hang Sửng Sốt",
            BookingEmail.ProgramText(TourProgramDto.For(Program, null)));
        Assert.EndsWith("(chương trình hiện hành)", BookingEmail.ProgramText(TourProgramDto.For(null, Program)));
        Assert.Null(BookingEmail.ProgramText(null));
    }
}
