using System.Globalization;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Admin.Departures;

/// <summary>Pure rules of the departure screens (dates, prices, seats), unit-tested without a database.</summary>
public static class DepartureRules
{
    public const int MaxBulkDates = 100;
    public const int MaxBulkSpanDays = 366;
    public const int MaxCapacity = 500;
    public const decimal MaxPrice = 1_000_000_000m;
    public const int MaxMeetingPointLength = 255;
    public const string MeetingTimeFormat = "HH:mm";

    /// <summary>A tour of N days returns on day N: a 3-day tour leaving on the 1st returns on the 3rd.</summary>
    public static DateOnly ReturnDate(DateOnly departure, int durationDays) =>
        departure.AddDays(Math.Max(1, durationDays) - 1);

    public static ValidDepartureTerms Terms(DepartureTermsInput input, ValidationErrors errors)
    {
        var location = Id(input.DepartureLocationId, "departureLocationId", "Vui lòng chọn điểm khởi hành.", errors);
        var branch = Id(input.OperatingBranchId, "operatingBranchId", "Vui lòng chọn chi nhánh điều hành.", errors);
        var capacity = input.Capacity ?? 0;
        var minGuests = input.MinGuests ?? 1;
        errors.AddIf(capacity is < 1 or > MaxCapacity, "capacity", $"Số chỗ từ 1 đến {MaxCapacity}.");
        errors.AddIf(minGuests < 1 || minGuests > Math.Max(capacity, 1), "minGuests",
            "Số khách tối thiểu từ 1 đến số chỗ.");
        AddPrice(input.AdultPrice, required: true, "adultPrice", errors);
        AddPrice(input.ChildPrice, required: false, "childPrice", errors);
        errors.AddIf(input.ChildPrice > input.AdultPrice, "childPrice", "Giá trẻ em không cao hơn giá người lớn.");
        AddPrice(input.InfantPrice, required: false, "infantPrice", errors);
        errors.AddIf(input.InfantPrice > input.AdultPrice, "infantPrice", "Giá em bé không cao hơn giá người lớn.");
        var closeDays = input.SalesCloseDays ?? DepartureSales.DefaultCloseDays;
        errors.AddIf(closeDays is < DepartureSales.MinCloseDays or > DepartureSales.MaxCloseDays, "salesCloseDays",
            $"Hạn chót nhận khách từ {DepartureSales.MinCloseDays} đến {DepartureSales.MaxCloseDays} ngày trước "
            + "khởi hành.");
        return new ValidDepartureTerms(location, branch, capacity, minGuests, input.AdultPrice ?? 0, input.ChildPrice,
            input.InfantPrice, input.IsNonRefundable, closeDays);
    }

    /// <summary>One line of text up to 255 characters, and a time written "HH:mm"; empty values clear them.</summary>
    public static MeetingPlan Meeting(string? point, string? time, ValidationErrors errors)
    {
        var place = BookingRequestValidator.SingleLine(point);
        errors.AddIf(place is { Length: > MaxMeetingPointLength }, "meetingPoint",
            $"Điểm tập trung tối đa {MaxMeetingPointLength} ký tự.");
        TimeOnly? at = null;
        if (!string.IsNullOrWhiteSpace(time))
        {
            var valid = TimeOnly.TryParseExact(time.Trim(), MeetingTimeFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var parsed);
            errors.AddIf(!valid, "meetingTime", "Giờ tập trung có dạng HH:mm, ví dụ 05:30.");
            if (valid) at = parsed;
        }
        return new MeetingPlan(place, at);
    }

    /// <summary>
    /// Whether the saved meeting point or time (time as "HH:mm") differs from the new plan; paid orders are told
    /// when it does. Clearing a value is a change too.
    /// </summary>
    public static bool MeetingChanged(string? oldPoint, string? oldTime, MeetingPlan next) =>
        !string.Equals(oldPoint, next.Point, StringComparison.Ordinal)
        || !string.Equals(oldTime, next.Time?.ToString(MeetingTimeFormat, CultureInfo.InvariantCulture),
            StringComparison.Ordinal);

    /// <summary>Sales open only for a future day, as on the booking side (departure_date &gt; today).</summary>
    public static void AddFutureDate(DateOnly? date, DateOnly today, string field, ValidationErrors errors) =>
        errors.AddIf(date is null || date <= today, field, "Ngày khởi hành phải sau hôm nay.");

    /// <summary>Every matching weekday in [from, to], at most <see cref="MaxBulkDates"/> of them.</summary>
    public static IReadOnlyList<DateOnly> WeeklyDates(BulkDeparturesRequest request, DateOnly today,
        ValidationErrors errors)
    {
        AddFutureDate(request.FromDate, today, "fromDate", errors);
        var weekdays = (request.Weekdays ?? []).Distinct().ToHashSet();
        errors.AddIf(weekdays.Count == 0 || weekdays.Any(day => day is < 0 or > 6), "weekdays",
            "Chọn ít nhất một thứ trong tuần.");
        if (request.FromDate is not { } from || request.ToDate is not { } to)
        {
            errors.AddIf(request.ToDate is null, "toDate", "Vui lòng chọn ngày kết thúc.");
            return [];
        }
        errors.AddIf(to < from, "toDate", "Ngày kết thúc phải từ ngày bắt đầu trở đi.");
        errors.AddIf(to.DayNumber - from.DayNumber > MaxBulkSpanDays, "toDate", "Khoảng tạo tối đa 1 năm.");
        if (to < from || to.DayNumber - from.DayNumber > MaxBulkSpanDays) return [];
        var dates = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(from.AddDays)
            .Where(date => weekdays.Contains((int)date.DayOfWeek)).ToList();
        errors.AddIf(weekdays.Count > 0 && dates.Count == 0, "weekdays", "Không có ngày nào khớp các thứ đã chọn.");
        errors.AddIf(dates.Count > MaxBulkDates, "toDate", $"Mỗi lần tạo tối đa {MaxBulkDates} lịch.");
        return dates;
    }

    /// <summary>
    /// Early, friendly refusal when the new capacity is below the seats already sold. The UPDATE re-checks
    /// <c>reserved_seats &lt;= @capacity</c> in SQL, which stays the real guard when two people act at once.
    /// </summary>
    public static void EnsureCapacityCoversReserved(int capacity, int reservedSeats)
    {
        if (capacity < reservedSeats)
            throw ApiException.Conflict($"Đã có {reservedSeats} chỗ được đặt, số chỗ không thể thấp hơn.");
    }

    public const int MinReasonLength = 5;
    public const int MaxReasonLength = 500;

    public static readonly IReadOnlyDictionary<string, string> StatusLabels = new Dictionary<string, string>
    {
        [DepartureStatus.Open] = "Mở bán", [DepartureStatus.Closed] = "Chốt danh sách / Ngừng bán",
        [DepartureStatus.Guaranteed] = "Đảm bảo khởi hành", [DepartureStatus.InProgress] = "Đang đi",
        [DepartureStatus.Completed] = "Hoàn thành", [DepartureStatus.Cancelled] = "Đã hủy",
    };

    /// <summary>
    /// Checks a status change against the life cycle and the calendar. Returns the trimmed reason: required to
    /// cancel, and to guarantee a departure whose paid guests are still under its minimum; otherwise null.
    /// </summary>
    public static string? CheckTransition(string from, string? to, DateOnly departure, DateOnly returnDate,
        DateOnly today, string? reason, int paidGuests = 0, int minGuests = 0)
    {
        if (to is null || !DepartureStatus.All.Contains(to)) throw Invalid("status", "Trạng thái không hợp lệ.");
        if (!DepartureStatus.Next.TryGetValue(from, out var next) || !next.Contains(to))
            throw ApiException.Conflict($"Không chuyển được từ \"{Label(from)}\" sang \"{Label(to)}\".");
        if (to == DepartureStatus.Open && departure <= today)
            throw ApiException.Conflict("Không mở bán lịch đã khởi hành.");
        if (to == DepartureStatus.InProgress && today < departure)
            throw ApiException.Conflict("Chưa tới ngày khởi hành, chưa chuyển sang đang đi được.");
        if (to == DepartureStatus.Completed && today < returnDate)
            throw ApiException.Conflict("Chuyến chưa tới ngày về, chưa hoàn thành được.");
        if (to == DepartureStatus.Cancelled) return Reason(reason, "Lý do hủy");
        if (to == DepartureStatus.Guaranteed && paidGuests < minGuests)
            return Reason(reason, $"Mới {paidGuests}/{minGuests} khách đã thanh toán: lý do");
        return null;
    }

    private static string Reason(string? reason, string what)
    {
        var text = reason?.Trim() ?? "";
        if (text.Length is < MinReasonLength or > MaxReasonLength)
            throw Invalid("reason", $"{what} từ {MinReasonLength} đến {MaxReasonLength} ký tự.");
        return text;
    }

    /// <summary>Friendly early refusal; the UPDATE repeats the status condition in SQL.</summary>
    public static void EnsureEditable(string status)
    {
        if (!DepartureStatus.Editable.Contains(status))
            throw ApiException.Conflict($"Lịch đang ở trạng thái \"{Label(status)}\", không sửa được nữa.");
    }

    public static string Label(string status) => StatusLabels.GetValueOrDefault(status, status);

    private static ApiValidationException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });

    private static void AddPrice(decimal? price, bool required, string field, ValidationErrors errors) =>
        errors.AddIf((required && price is null) || price is < 0 or > MaxPrice, field, "Giá không hợp lệ.");

    private static ulong Id(string? raw, string field, string message, ValidationErrors errors)
    {
        if (ResourceId.TryParse(raw, out var id)) return id;
        errors.Add(field, message);
        return 0;
    }
}
