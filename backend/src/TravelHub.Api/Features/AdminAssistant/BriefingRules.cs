using System.Globalization;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.AdminAssistant;

/// <summary>A departure still selling (open or guaranteed) whose sales cut-off is passed or near.</summary>
public sealed record DepartureCutOffRow(string DepartureId, string TourCode, string TourTitle, DateOnly DepartureDate,
    string Status, int SalesCloseDays, int Capacity, int ReservedSeats);

/// <summary>A hotel or flight order still waiting for the partner although it was placed long ago.</summary>
public sealed record PartnerOverdueRow(string BookingId, string BookingCode, string ServiceType, DateTime CreatedAt);

/// <summary>
/// Which findings need doing and how urgently. Pure and deterministic, so the briefing is the same with or without
/// the model: the model only phrases a summary over this list.
/// </summary>
public static class BriefingRules
{
    /// <summary>A departure whose last sales day is within this many days gets a reminder.</summary>
    public const int CutOffWarningDays = 2;
    /// <summary>Under its minimum and leaving within this many days: decide now (guarantee or cancel).</summary>
    public const int UrgentUnderMinimumDays = 3;
    /// <summary>A pending refund older than this has waited too long.</summary>
    public const int RefundPendingDays = 3;
    /// <summary>Partner orders show from <see cref="PartnerOverdueHours"/>; from this many hours they are urgent.</summary>
    public const int PartnerUrgentHours = 48;
    public const int PartnerOverdueHours = 24;
    public const int MaxTasks = 15;

    public static IReadOnlyList<AdminBriefingTask> DepartureTasks(IReadOnlyList<DepartureCutOffRow> cutOffs,
        IReadOnlyList<UnderMinimumDepartureDto> underMinimum, DateOnly today)
    {
        var tasks = cutOffs.Select(row => CutOffTask(row, today)).OfType<AdminBriefingTask>().ToList();
        tasks.AddRange(underMinimum.Select(row =>
        {
            var days = row.DepartureDate.DayNumber - today.DayNumber;
            return new AdminBriefingTask(days <= UrgentUnderMinimumDays ? BriefingPriority.High : BriefingPriority.Medium,
                DepartureTitle(row.TourCode, row.DepartureDate),
                $"Chưa đủ khách tối thiểu: {row.ConfirmedGuests}/{row.MinGuests} khách đã thanh toán, đi sau {days} ngày."
                + " Cần quyết định Đảm bảo khởi hành hoặc hủy lịch.", DepartureCard(row.DepartureId, row.TourCode));
        }));
        return Sorted(tasks);
    }

    private static AdminBriefingTask? CutOffTask(DepartureCutOffRow row, DateOnly today)
    {
        var daysLeft = row.DepartureDate.DayNumber - today.DayNumber;
        var title = DepartureTitle(row.TourCode, row.DepartureDate);
        var card = DepartureCard(row.DepartureId, row.TourCode);
        if (daysLeft <= row.SalesCloseDays)
            return new AdminBriefingTask(BriefingPriority.High, title,
                "Đã qua hạn chót nhận khách nhưng lịch chưa Chốt danh sách.", card);
        var salesDays = daysLeft - row.SalesCloseDays;
        if (salesDays > CutOffWarningDays || row.Status != DepartureStatus.Open) return null;
        return new AdminBriefingTask(BriefingPriority.Low, title,
            $"Còn {salesDays} ngày nhận khách, còn {row.Capacity - row.ReservedSeats} chỗ trống.", card);
    }

    public static IReadOnlyList<AdminBriefingTask> RefundTasks(IReadOnlyList<RefundQueueItemDto> refunds,
        DateTime nowUtc) => Sorted(refunds.Select(refund => RefundTask(refund, nowUtc)).OfType<AdminBriefingTask>());

    private static AdminBriefingTask? RefundTask(RefundQueueItemDto refund, DateTime nowUtc)
    {
        var days = (int)(nowUtc - refund.CreatedAt).TotalDays;
        var reason = refund.Status switch
        {
            RefundStatus.Failed when refund.RetriedById is null => (BriefingPriority.High,
                "Hoàn tiền thất bại, chưa tạo lại khoản hoàn."),
            RefundStatus.Pending when days >= RefundPendingDays => (BriefingPriority.High,
                $"Chờ xử lý {days} ngày{(refund.NeedsSecondApprover ? ", cần người thứ hai xác nhận" : "")}."),
            RefundStatus.Pending when refund.NeedsSecondApprover => (BriefingPriority.Medium,
                "Có miễn/giảm phí so với bảng phí: cần người thứ hai (khác người tạo) xác nhận đã hoàn."),
            _ => ((string, string)?)null,
        };
        if (reason is not var (priority, text)) return null;
        var title = "Hoàn tiền đơn " + refund.BookingCode;
        return new AdminBriefingTask(priority, title, $"{text} Số tiền {Money(refund.Amount)}.",
            new AdminCardDto(AdminCardKinds.Refund, title, "/admin/bookings/" + refund.BookingId));
    }

    public static IReadOnlyList<AdminBriefingTask> PartnerTasks(IReadOnlyList<PartnerOverdueRow> rows,
        DateTime nowUtc) => Sorted(rows.Select(row =>
    {
        var hours = (int)(nowUtc - row.CreatedAt).TotalHours;
        var kind = row.ServiceType == ServiceType.Hotel ? "khách sạn" : "vé máy bay";
        return new AdminBriefingTask(hours >= PartnerUrgentHours ? BriefingPriority.High : BriefingPriority.Medium,
            $"Đơn {kind} {row.BookingCode}", $"Chờ đối tác xác nhận {hours} giờ. Cần liên hệ đối tác hoặc báo khách.",
            BookingCard(row.BookingId, row.BookingCode));
    }));

    /// <summary>Most urgent first; within a priority the order of the rows (soonest, oldest) is kept.</summary>
    public static IReadOnlyList<AdminBriefingTask> Sorted(IEnumerable<AdminBriefingTask> tasks) =>
        tasks.OrderBy(task => BriefingPriority.Rank(task.Priority)).Take(MaxTasks).ToList();

    public static string Summary(IReadOnlyList<AdminBriefingTask> tasks)
    {
        if (tasks.Count == 0) return "Không có việc nào cần xử lý gấp trong phạm vi của bạn.";
        var urgent = tasks.Count(task => task.Priority == BriefingPriority.High);
        return $"Hôm nay có {tasks.Count} việc cần xử lý, trong đó {urgent} việc gấp.";
    }

    public static string Money(decimal amount) => TourBudgetRules.Money(amount);

    public static AdminCardDto BookingCard(string bookingId, string code) =>
        new(AdminCardKinds.Booking, "Đơn " + code, "/admin/bookings/" + bookingId);

    private static AdminCardDto DepartureCard(string departureId, string tourCode) =>
        new(AdminCardKinds.Departure, "Danh sách đoàn " + tourCode, $"/admin/departures/{departureId}/manifest");

    private static string DepartureTitle(string tourCode, DateOnly date) =>
        $"Lịch {tourCode} ngày {date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}";
}
