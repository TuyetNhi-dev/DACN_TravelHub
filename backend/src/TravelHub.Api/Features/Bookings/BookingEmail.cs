using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using TravelHub.Api.Common.Email;
using TravelHub.Api.Common.Time;

namespace TravelHub.Api.Features.Bookings;

/// <summary>
/// Vietnamese booking emails (seat hold created, payment received, cancelled, refunded), as HTML and plain
/// text. Pure: the caller supplies a booking loaded with its customer.
/// </summary>
public static partial class BookingEmail
{
    private const string DateFormat = "dd/MM/yyyy";
    private const string DateTimeFormat = "HH:mm dd/MM/yyyy";
    private const string TicketPathSuffix = "/ve";
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");
    // Same simulated hotline as the site (frontend SITE_CONTACT, AssistantRules).
    private const string SupportHotline = Assistant.AssistantRules.Hotline;
    private const string SupportHours = Assistant.AssistantRules.HotlineHours;

    private sealed record Link(string Label, string Url);

    private sealed record Content(string Subject, string Title, string Intro,
        IReadOnlyList<(string Label, string Value)> Rows, IReadOnlyList<Link> Links, string Note);

    /// <summary>Sent right after a tour order is created; the order cancels itself when the hold runs out.</summary>
    public static EmailMessage BuildHoldCreated(BookingDetailDto booking, BookingCustomerDto customer,
        DateTime holdExpiresAtUtc, string frontendBaseUrl)
    {
        var deadline = FormatTime(holdExpiresAtUtc);
        return Compose(customer, new Content(
            $"Đơn {booking.Code} đang được giữ chỗ, vui lòng thanh toán trước {deadline}",
            "Đơn đang giữ chỗ",
            $"SàiHành đã giữ chỗ cho đơn {booking.Code}. Vui lòng thanh toán trước {deadline} (giờ Việt Nam).",
            [.. Details(booking), ("Giữ chỗ đến", deadline)],
            OwnerLinks(booking, customer, [new Link("Thanh toán đơn", BookingUrl(booking, frontendBaseUrl))]),
            "Sau thời hạn trên, đơn tự động hủy và chỗ được trả lại. Nếu bạn không đặt đơn này, hãy bỏ qua email."));
    }

    /// <summary>Hotel or ordinary flight: the partner confirmed; the customer pays by the deadline.</summary>
    public static EmailMessage BuildPartnerConfirmed(BookingDetailDto booking, BookingCustomerDto customer,
        DateTime paymentDueUtc, string frontendBaseUrl)
    {
        var deadline = FormatTime(paymentDueUtc);
        return Compose(customer, new Content(
            $"Đối tác đã xác nhận đơn {booking.Code} – mời thanh toán trước {deadline}",
            "Đối tác đã xác nhận",
            $"Đối tác đã xác nhận còn chỗ cho đơn {booking.Code}. Vui lòng thanh toán trước {deadline} (giờ Việt Nam).",
            [.. Details(booking), ("Mã xác nhận đối tác", booking.SupplierConfirmationCode ?? ""),
                ("Hạn thanh toán", deadline)],
            OwnerLinks(booking, customer, [new Link("Thanh toán đơn", BookingUrl(booking, frontendBaseUrl))]),
            "Sau thời hạn trên, đơn tự động hủy. Giá giữ nguyên như trên đơn."));
    }

    /// <summary>Hotel or ordinary flight: the partner could not take the order; nothing was paid.</summary>
    public static EmailMessage BuildPartnerRejected(BookingDetailDto booking, BookingCustomerDto customer,
        string reason, string frontendBaseUrl) =>
        Compose(customer, new Content(
            $"Đối tác từ chối đơn {booking.Code}",
            "Đối tác từ chối",
            $"Rất tiếc, đối tác không nhận được đơn {booking.Code} của bạn.",
            [.. Details(booking), ("Lý do", reason)],
            OwnerLinks(booking, customer, [new Link("Xem đơn", BookingUrl(booking, frontendBaseUrl))]),
            "Đơn chưa thanh toán nên bạn không mất phí. Bạn có thể chọn khách sạn hoặc chuyến bay khác; cần hỗ trợ, "
            + "hãy trả lời email này."));

    /// <summary>Sent once, when the order moves to confirmed after payment (simulated or VNPAY).</summary>
    public static EmailMessage BuildPaymentReceived(BookingDetailDto booking, BookingCustomerDto customer,
        string frontendBaseUrl)
    {
        var bookingUrl = BookingUrl(booking, frontendBaseUrl);
        // Only tours have an e-ticket page (Tickets feature).
        Link[] links = booking.ServiceType == ServiceType.Tour
            ? [new Link("Xem vé điện tử", bookingUrl + TicketPathSuffix), new Link("Xem đơn", bookingUrl)]
            : [new Link("Xem đơn", bookingUrl)];
        var paidAt = booking.PaidAt is { } paid ? FormatTime(paid) : "";
        if (booking.Payment is { BalanceDue: > 0 } owing) return BuildDepositReceived(booking, customer, owing, paidAt,
            frontendBaseUrl);
        return Compose(customer, new Content(
            $"Đã thanh toán đơn {booking.Code}",
            "Thanh toán thành công",
            $"SàiHành đã nhận thanh toán cho đơn {booking.Code}. Đơn của bạn đã được xác nhận.",
            [.. Details(booking), ("Thời gian thanh toán", paidAt)],
            OwnerLinks(booking, customer, links),
            "Vui lòng mang vé điện tử hoặc mã đơn khi đến điểm hẹn. Cần hỗ trợ, hãy trả lời email này."));
    }

    /// <summary>
    /// Sent once an order is cancelled, by the customer, by staff or because the company cancelled the departure.
    /// <paramref name="refund"/> is what is owed back (0 when nothing is); null when the order was never paid.
    /// </summary>
    public static EmailMessage BuildCancelled(BookingDetailDto booking, BookingCustomerDto customer, decimal? refund,
        string? reason, string frontendBaseUrl)
    {
        var refundText = refund switch
        {
            null => "Đơn chưa thanh toán",
            0 => "Không hoàn tiền",
            { } amount => Money(amount),
        };
        IEnumerable<(string, string)> extra = reason is null
            ? [("Số tiền hoàn", refundText)]
            : [("Lý do", reason), ("Số tiền hoàn", refundText)];
        return Compose(customer, new Content(
            $"Đơn {booking.Code} đã được hủy",
            "Đơn đã hủy",
            $"Đơn {booking.Code} của bạn đã được hủy.",
            [.. Details(booking), .. extra],
            OwnerLinks(booking, customer, [new Link("Xem đơn", BookingUrl(booking, frontendBaseUrl))]),
            refund is > 0
                ? "Khoản hoàn được chuyển về phương thức bạn đã thanh toán; SàiHành gửi email khi hoàn xong. "
                  + "Thanh toán mô phỏng (thử nghiệm) không chuyển tiền thật."
                : "Cần hỗ trợ, hãy trả lời email này."));
    }

    /// <summary>Sent when staff record a refund as made on the payment gateway.</summary>
    public static EmailMessage BuildRefundCompleted(BookingDetailDto booking, BookingCustomerDto customer,
        decimal amount, string frontendBaseUrl) =>
        Compose(customer, new Content(
            $"Đã hoàn tiền đơn {booking.Code}",
            "Hoàn tiền thành công",
            $"SàiHành đã hoàn {Money(amount)} cho đơn {booking.Code}.",
            [.. Details(booking), ("Số tiền đã hoàn", Money(amount))],
            OwnerLinks(booking, customer, [new Link("Xem đơn", BookingUrl(booking, frontendBaseUrl))]),
            "Tiền có thể mất vài ngày làm việc để về tài khoản, tùy ngân hàng của bạn."));

    /// <summary>
    /// Sent once, a few days before a confirmed tour leaves: when and where to meet (or that staff will call), what
    /// to bring, the hotline and the e-ticket. Passenger notes are never part of it.
    /// </summary>
    public static EmailMessage BuildDepartureReminder(BookingDetailDto booking, BookingCustomerDto customer,
        ReminderTrip trip, string frontendBaseUrl)
    {
        var day = trip.DepartureDate.ToString(DateFormat, Vietnamese);
        var bookingUrl = BookingUrl(booking, frontendBaseUrl);
        var meetingTime = trip.MeetingTime?.ToString("HH:mm", Vietnamese);
        List<(string Label, string Value)> rows =
        [
            ("Mã đơn", booking.Code), ("Tour", booking.Title), ("Ngày khởi hành", day),
            ("Khởi hành từ", trip.DepartureFrom),
            ("Điểm tập trung", trip.MeetingPoint ?? ReminderTrip.MeetingFallback),
        ];
        if (meetingTime is not null) rows.Add(("Giờ tập trung", $"{meetingTime} ngày {day}"));
        if (booking.Passengers.Count > 0) rows.Add(("Số khách", booking.Passengers.Count.ToString(Vietnamese)));
        if (ProgramText(booking.Program) is { } program) rows.Add(("Chương trình", program));
        rows.Add(("Hotline", $"{SupportHotline} ({SupportHours})"));
        return Compose(customer, new Content(
            $"Nhắc lịch: {booking.Title} khởi hành ngày {day}",
            "Sắp tới ngày khởi hành",
            $"Chuyến đi của đơn {booking.Code} khởi hành ngày {day}. Dưới đây là thông tin tập trung và giấy tờ cần mang.",
            rows,
            OwnerLinks(booking, customer, [new Link("Xem vé điện tử", bookingUrl + TicketPathSuffix),
                new Link("Xem đơn", bookingUrl)]),
            "Giấy tờ cần mang: căn cước công dân hoặc hộ chiếu còn hạn của từng khách; trẻ em mang giấy khai sinh "
                + "(bản sao). Mang vé điện tử (mã QR) hoặc mã đơn để check-in. Có thay đổi, hãy gọi hotline."));
    }

    /// <summary>Staff removed some travellers from a paid tour order (6b); the QR was issued again.</summary>
    public static EmailMessage BuildPassengersCancelled(BookingDetailDto booking, BookingCustomerDto customer,
        IReadOnlyList<string> names, decimal refund, string frontendBaseUrl)
    {
        var bookingUrl = BookingUrl(booking, frontendBaseUrl);
        return Compose(customer, new Content(
            $"Đơn {booking.Code}: đã hủy {names.Count} khách",
            "Đã hủy bớt khách",
            $"SàiHành đã hủy {names.Count} khách khỏi đơn {booking.Code} theo yêu cầu.",
            [.. Details(booking), ("Khách đã hủy", string.Join(", ", names)), ("Số tiền hoàn", Money(refund))],
            OwnerLinks(booking, customer, [new Link("Xem vé điện tử mới", bookingUrl + TicketPathSuffix),
                new Link("Xem đơn", bookingUrl)]),
            "Vé cũ (mã QR in trước đây) không còn dùng được: vui lòng dùng vé mới. "
            + "Khoản hoàn được chuyển về phương thức bạn đã thanh toán."));
    }

    /// <summary>Staff moved a paid tour order to another departure of the same tour (6c); new QR issued.</summary>
    public static EmailMessage BuildDateChanged(BookingDetailDto booking, BookingCustomerDto customer, decimal refund,
        Admin.Departures.MeetingPlan meeting, string frontendBaseUrl)
    {
        var day = booking.StartDate?.ToString(DateFormat, Vietnamese) ?? "";
        var bookingUrl = BookingUrl(booking, frontendBaseUrl);
        List<(string Label, string Value)> rows =
        [
            ("Mã đơn", booking.Code), ("Tour", booking.Title), ("Ngày khởi hành mới", day),
            ("Điểm tập trung", meeting.Point ?? ReminderTrip.MeetingFallback),
        ];
        if (meeting.Time is { } time) rows.Add(("Giờ tập trung", $"{time.ToString("HH:mm", Vietnamese)} ngày {day}"));
        rows.Add(("Số tiền hoàn", Money(refund)));
        return Compose(customer, new Content(
            $"Đơn {booking.Code}: đã đổi ngày khởi hành sang {day}",
            "Đã đổi ngày khởi hành",
            $"SàiHành đã đổi ngày khởi hành của đơn {booking.Code} sang {day} theo yêu cầu.",
            rows,
            OwnerLinks(booking, customer, [new Link("Xem vé điện tử mới", bookingUrl + TicketPathSuffix),
                new Link("Xem đơn", bookingUrl)]),
            "Vé cũ (mã QR in trước đây) không còn dùng được: vui lòng dùng vé mới."));
    }

    /// <summary>Sent to every paid order when staff change where or when the group meets.</summary>
    public static EmailMessage BuildMeetingChanged(BookingDetailDto booking, BookingCustomerDto customer,
        Admin.Departures.MeetingPlan meeting, string frontendBaseUrl)
    {
        var day = booking.StartDate?.ToString(DateFormat, Vietnamese) ?? "";
        List<(string Label, string Value)> rows =
        [
            ("Mã đơn", booking.Code), ("Tour", booking.Title), ("Ngày khởi hành", day),
            ("Điểm tập trung mới", meeting.Point ?? ReminderTrip.MeetingFallback),
        ];
        if (meeting.Time is { } time)
            rows.Add(("Giờ tập trung mới", $"{time.ToString("HH:mm", Vietnamese)} ngày {day}"));
        rows.Add(("Hotline", $"{SupportHotline} ({SupportHours})"));
        return Compose(customer, new Content(
            $"Thay đổi điểm/giờ tập trung: {booking.Title} ngày {day}",
            "Thay đổi điểm/giờ tập trung",
            $"SàiHành vừa cập nhật điểm hoặc giờ tập trung của chuyến đi trong đơn {booking.Code}.",
            rows,
            OwnerLinks(booking, customer, [new Link("Xem đơn", BookingUrl(booking, frontendBaseUrl))]),
            "Vui lòng có mặt đúng điểm và giờ mới. Thắc mắc, hãy gọi hotline hoặc trả lời email này."));
    }

    /// <summary>Day titles of the program sold with the order; older orders say it is the current program.</summary>
    public static string? ProgramText(TourProgramDto? program)
    {
        if (program is null || program.Itinerary.Count == 0) return null;
        var days = string.Join("; ", program.Itinerary.Select(day => $"Ngày {day.DayNumber}: {day.Title}"));
        return program.IsCurrent ? $"{days} (chương trình hiện hành)" : days;
    }

    /// <summary>
    /// The account holder always gets the email; on an order booked for someone else (đặt hộ) the contact gets it too,
    /// unless they gave no email or the same address (compared case-insensitively, as emails are stored lower-cased).
    /// </summary>
    public static IReadOnlyList<BookingCustomerDto> Recipients(BookingCustomerDto owner, BookingContactDto? contact)
    {
        if (contact?.Email is not { } email || string.Equals(email, owner.Email, StringComparison.OrdinalIgnoreCase))
            return [owner];
        return [owner, new BookingCustomerDto(owner.Id, contact.FullName, email, contact.Phone)];
    }

    /// <summary>
    /// Order pages open only for the account holder, so the đặt hộ contact gets the facts without links.
    /// </summary>
    private static IReadOnlyList<Link> OwnerLinks(BookingDetailDto booking, BookingCustomerDto recipient,
        IReadOnlyList<Link> links) =>
        booking.Customer is null || string.Equals(booking.Customer.Email, recipient.Email,
            StringComparison.OrdinalIgnoreCase) ? links : [];

    private static IEnumerable<(string Label, string Value)> Details(BookingDetailDto booking)
    {
        yield return ("Mã đơn", booking.Code);
        yield return ("Dịch vụ", booking.Title);
        if (booking.StartDate is { } start) yield return ("Ngày khởi hành", start.ToString(DateFormat, Vietnamese));
        if (booking.Passengers.Count > 0) yield return ("Số khách", booking.Passengers.Count.ToString(Vietnamese));
        yield return ("Tổng tiền", Money(booking.Total));
    }

    private static string Money(decimal amount) => amount.ToString("N0", Vietnamese) + " ₫";

    private static string BookingUrl(BookingDetailDto booking, string frontendBaseUrl) =>
        $"{frontendBaseUrl.TrimEnd('/')}/don-hang/{Uri.EscapeDataString(booking.Id)}";

    private static string FormatTime(DateTime utc) =>
        VietnamClock.ToVietnamTime(utc).ToString(DateTimeFormat, Vietnamese);

    private static EmailMessage Compose(BookingCustomerDto customer, Content content)
    {
        var text = new StringBuilder($"Xin chào {customer.FullName},\n\n{content.Intro}\n\n");
        foreach (var (label, value) in content.Rows) text.Append($"{label}: {value}\n");
        text.Append('\n');
        foreach (var link in content.Links) text.Append($"{link.Label}: {link.Url}\n");
        text.Append($"\n{content.Note}\n\nSàiHành\n");
        return new EmailMessage(customer.Email, customer.FullName, content.Subject, Html(customer, content),
            text.ToString());
    }

    private static string Html(BookingCustomerDto customer, Content content)
    {
        static string E(string value) => HtmlEncoder.Default.Encode(value);
        var rows = string.Concat(content.Rows.Select(row =>
            $"<tr><td style=\"padding:6px 0;color:#586f7a\">{E(row.Label)}</td>"
            + $"<td style=\"padding:6px 0;text-align:right;font-weight:700\">{E(row.Value)}</td></tr>"));
        var links = string.Concat(content.Links.Select(link =>
            $"<p style=\"margin:8px 0\"><a href=\"{E(link.Url)}\" style=\"color:#0079ad\">{E(link.Label)}</a></p>"));
        return $"""
            <!doctype html>
            <html lang="vi"><body style="margin:0;padding:24px;background:#f5f9fa;
              font-family:Arial,sans-serif;color:#142f3d">
            <table role="presentation" width="100%" style="max-width:520px;margin:0 auto;background:#ffffff;
              border-radius:16px;border:1px solid #dce8ec"><tr><td style="padding:32px">
            <p style="margin:0 0 4px;font-size:22px;font-weight:800;color:#bd267e">SàiHành</p>
            <h1 style="margin:16px 0 8px;font-size:20px">{E(content.Title)}</h1>
            <p style="line-height:1.6">Xin chào {E(customer.FullName)}, {E(content.Intro)}</p>
            <table role="presentation" width="100%" style="margin:16px 0;font-size:14px">{rows}</table>
            {links}
            <p style="font-size:13px;color:#586f7a;line-height:1.6">{E(content.Note)}</p>
            </td></tr></table></body></html>
            """;
    }
}
