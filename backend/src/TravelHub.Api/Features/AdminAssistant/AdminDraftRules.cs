using System.Globalization;
using System.Text;
using System.Text.Json;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.AdminAssistant.Tools;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.ServiceRequests;

namespace TravelHub.Api.Features.AdminAssistant;

/// <summary>Prompts and rule drafts of "Soạn nháp bằng AI". The rule drafts use only system data.</summary>
public static class AdminDraftRules
{
    /// <summary>Departures this many days either side of the asked date count as matching.</summary>
    public const int DateWindowDays = 7;
    public const string DateFormat = "dd/MM/yyyy";

    private static readonly Dictionary<string, string> RequestLabels = new()
    {
        [ServiceRequestType.AttractionTickets] = "vé tham quan", [ServiceRequestType.CarRental] = "thuê xe",
        [ServiceRequestType.Visa] = "làm visa", [ServiceRequestType.GroupTour] = "tour đoàn",
    };

    private static readonly Dictionary<string, decimal?> GroupBudgets = new()
    {
        ["under_3m"] = 3_000_000m, ["3m_5m"] = 5_000_000m, ["5m_10m"] = 10_000_000m, ["over_10m"] = null,
    };

    private static readonly Dictionary<string, string> ItemStatusLabels = new()
    {
        [BookingItemStatus.Pending] = "Đang giữ chỗ, chờ thanh toán",
        [BookingItemStatus.AwaitingSupplier] = "Chờ đối tác xác nhận",
        [BookingItemStatus.AwaitingPayment] = "Đối tác đã xác nhận, chờ khách thanh toán",
        [BookingItemStatus.Confirmed] = "Đã thanh toán, đã xác nhận",
        [BookingItemStatus.Cancelled] = "Đã hủy", [BookingItemStatus.Completed] = "Đã hoàn thành",
        [BookingItemStatus.Failed] = "Thất bại",
    };

    public static string ServiceRequestPrompt(DateOnly today) => string.Join("\n",
        AdminAssistantRules.SystemPrompt(AdminRoleLevel.Staff, today),
        "Việc: soạn NHÁP thư trả lời yêu cầu tư vấn dưới đây, lịch sự, xưng \"SàiHành\", gọi khách là \"anh/chị\".",
        $"Gọi tour_options để tìm lịch còn nhận khách; đưa tối đa {TourOptionsTool.MaxOptions} lựa chọn, chép ĐÚNG tên "
            + "tour, ngày, giá, số chỗ từ kết quả. Không có kết quả phù hợp: nói rõ chưa có lịch phù hợp và nhân viên "
            + "sẽ liên hệ báo giá. Yêu cầu không phải tour (thuê xe, visa): không bịa giá, hẹn liên hệ báo giá.",
        "Không hứa giữ giá, không hứa còn chỗ, không giảm giá. Chỉ viết nội dung thư, không giải thích thêm.");

    public static string BookingPrompt(DateOnly today) => string.Join("\n",
        AdminAssistantRules.SystemPrompt(AdminRoleLevel.Staff, today),
        "Việc: tóm tắt đơn dưới đây cho nhân viên trong 4–6 dòng \"- \": trạng thái, bước tiếp theo, hạn thanh toán "
            + "(giờ Việt Nam), ghi chú hành khách quan trọng, thay đổi gần đây. Chỉ dùng số liệu trong dữ liệu đơn.");

    /// <summary>The request as the model reads it: no phone or email, everything the customer wrote wrapped.</summary>
    public static string RequestMessage(ServiceRequestDetailDto request) =>
        $"Yêu cầu {Label(request.Summary.ServiceType)}, mã {request.Summary.Code}.\n" + AdminAssistantRules.Untrusted(
            $"Tên khách: {request.Summary.FullName}\nChi tiết: {request.Details.GetRawText()}\n"
            + $"Ghi chú: {request.CustomerNote}");

    /// <summary>The tour search the rule draft runs; null for services the catalogue does not sell.</summary>
    public static TourOptionQuery? OptionQuery(ServiceRequestDetailDto request)
    {
        var details = request.Details;
        return request.Summary.ServiceType switch
        {
            ServiceRequestType.AttractionTickets => Around(Text(details, "destination"), Date(details, "visitDate"),
                null, Int(details, "adults") + Int(details, "children")),
            ServiceRequestType.GroupTour => Around(null, Date(details, "startDate"),
                GroupBudgets.GetValueOrDefault(Text(details, "budget") ?? ""), Int(details, "groupSize")),
            _ => null,
        };
    }

    /// <summary>Dates the request itself gives: a draft may repeat them.</summary>
    public static IEnumerable<DateOnly> RequestDates(ServiceRequestDetailDto request) =>
        new[] { "visitDate", "startDate", "endDate", "departDate", "returnDate", "travelDate" }
            .Select(name => Date(request.Details, name)).OfType<DateOnly>();

    public static string ServiceRequestReply(ServiceRequestDetailDto request, IReadOnlyList<TourOptionDto>? options)
    {
        var text = new StringBuilder($"Chào anh/chị {request.Summary.FullName},\n")
            .Append($"SàiHành cảm ơn anh/chị đã gửi yêu cầu {Label(request.Summary.ServiceType)} ")
            .Append($"(mã {request.Summary.Code}).\n");
        if (options is null)
            text.Append("Nhân viên SàiHành sẽ liên hệ anh/chị để tư vấn và báo giá chi tiết.\n");
        else if (options.Count == 0)
            text.Append("Hiện SàiHành chưa có lịch khởi hành phù hợp với yêu cầu trong hệ thống; nhân viên sẽ liên hệ ")
                .Append("để tư vấn và báo giá chi tiết.\n");
        else
        {
            text.Append("Hiện SàiHành còn nhận khách các lịch sau:\n");
            foreach (var option in options) text.Append("- ").Append(Option(option)).Append('\n');
            text.Append("Giá và số chỗ có thể thay đổi đến khi anh/chị đặt và thanh toán.\n");
        }
        return text.Append("Trân trọng,\nSàiHành").ToString();
    }

    public static string BookingSummary(BookingFacts facts)
    {
        var lines = new List<string>
        {
            $"- Đơn {facts.Code} ({facts.Title}): {ItemStatusLabels.GetValueOrDefault(facts.ItemStatus, facts.ItemStatus)}.",
            "- Bước tiếp theo: " + NextStep(facts),
        };
        if (facts.StartDate is { } start) lines.Add($"- Ngày sử dụng dịch vụ: {Day(start)}.");
        if (facts.AmountPaid is { } paid && facts.PaymentPlan == PaymentPlan.Deposit)
            lines.Add($"- Thanh toán (đặt cọc): đã trả {BriefingRules.Money(paid)}, còn lại "
                + $"{BriefingRules.Money(facts.BalanceDue)}.");
        if (facts.PassengerNotes.Count > 0)
            lines.Add("- Ghi chú hành khách: " + string.Join("; ", facts.PassengerNotes.Select(Unwrap)));
        if (facts.RecentChanges.Count > 0)
            lines.Add("- Thay đổi gần đây: " + string.Join("; ", facts.RecentChanges.Select(c => c.Summary)));
        return string.Join("\n", lines);
    }

    private static string NextStep(BookingFacts facts) => facts.ItemStatus switch
    {
        BookingItemStatus.Pending when facts.HoldExpiresAt is { } hold => $"khách cần thanh toán trước {Time(hold)}.",
        BookingItemStatus.AwaitingSupplier => "liên hệ đối tác xác nhận chỗ, rồi báo khách.",
        BookingItemStatus.AwaitingPayment when facts.PaymentDueAt is { } due =>
            $"khách cần thanh toán trước {Time(due)}.",
        BookingItemStatus.Confirmed when facts.BalanceDue > 0 && facts.BalanceDueAt is { } due =>
            $"khách cần thanh toán phần còn lại {BriefingRules.Money(facts.BalanceDue)} trước {Time(due)} (quá hạn "
            + "đơn tự hủy theo chính sách hủy).",
        BookingItemStatus.Confirmed => facts.StartDate is { } start ? $"chuẩn bị dịch vụ cho ngày {Day(start)}."
            : "không cần thao tác thêm.",
        BookingItemStatus.Cancelled or BookingItemStatus.Failed => "kiểm tra khoản hoàn tiền (nếu có) trên trang đơn.",
        _ => "không cần thao tác thêm.",
    };

    private static string Option(TourOptionDto option)
    {
        var child = option.ChildPrice is { } price ? $", trẻ em {BriefingRules.Money(price)}" : "";
        return $"{option.TourTitle} ({option.TourCode}): khởi hành {Day(option.DepartureDate)}, về "
            + $"{Day(option.ReturnDate)}, giá người lớn {BriefingRules.Money(option.AdultPrice)}{child}, "
            + $"còn {option.SeatsLeft} chỗ.";
    }

    private static string Unwrap(string wrapped) => wrapped.Replace(AdminAssistantRules.UntrustedStart, "")
        .Replace(AdminAssistantRules.UntrustedEnd, "").Trim();

    private static TourOptionQuery? Around(string? text, DateOnly? date, decimal? maxPrice, int guests) =>
        new(text, date?.AddDays(-DateWindowDays), date?.AddDays(DateWindowDays), maxPrice, Math.Max(1, guests));

    private static string Label(string type) => RequestLabels.GetValueOrDefault(type, "tư vấn");
    private static string Day(DateOnly day) => day.ToString(DateFormat, CultureInfo.InvariantCulture);
    private static string Time(DateTime utc) =>
        VietnamClock.ToVietnamTime(utc).ToString("HH:mm " + DateFormat, CultureInfo.InvariantCulture);

    private static string? Text(JsonElement details, string name) =>
        details.ValueKind == JsonValueKind.Object && details.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static DateOnly? Date(JsonElement details, string name) =>
        DateOnly.TryParseExact(Text(details, name), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None,
            out var day) ? day : null;

    private static int Int(JsonElement details, string name) =>
        details.ValueKind == JsonValueKind.Object && details.TryGetProperty(name, out var value)
            && value.TryGetInt32(out var number) ? number : 0;
}
