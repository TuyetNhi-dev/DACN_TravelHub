using TravelHub.Api.Common.Email;
using TravelHub.Api.Common.Time;

namespace TravelHub.Api.Features.Bookings;

/// <summary>Emails of "Đặt cọc": the deposit received (what is left and by when) and the one balance reminder.
/// </summary>
public static partial class BookingEmail
{
    private const string OverdueRule = "Quá hạn chưa thanh toán, đơn sẽ tự hủy theo chính sách hủy.";

    private static EmailMessage BuildDepositReceived(BookingDetailDto booking, BookingCustomerDto customer,
        BookingPaymentDto payment, string paidAt, string frontendBaseUrl) =>
        Compose(customer, new Content(
            $"Đã nhận tiền cọc đơn {booking.Code}",
            "Đặt cọc thành công",
            $"SàiHành đã nhận tiền cọc cho đơn {booking.Code}. Chỗ của bạn đã được giữ chắc chắn.",
            [.. Details(booking), ("Thời gian thanh toán", paidAt), ("Đã thanh toán", Money(payment.AmountPaid)),
                ("Còn lại", Money(payment.BalanceDue)), ("Hạn thanh toán phần còn lại", DueText(payment))],
            OwnerLinks(booking, customer, [new Link("Thanh toán phần còn lại", BookingUrl(booking, frontendBaseUrl))]),
            "Vé điện tử có sau khi thanh toán đủ. " + OverdueRule));

    public static EmailMessage BuildBalanceReminder(BookingDetailDto booking, BookingCustomerDto customer,
        string frontendBaseUrl)
    {
        var payment = booking.Payment ?? new BookingPaymentDto(PaymentPlan.Deposit, null, 0, 0, null);
        return Compose(customer, new Content(
            $"Nhắc thanh toán phần còn lại đơn {booking.Code}",
            "Sắp đến hạn thanh toán phần còn lại",
            $"Đơn {booking.Code} còn {Money(payment.BalanceDue)} chưa thanh toán.",
            [.. Details(booking), ("Còn lại", Money(payment.BalanceDue)), ("Hạn thanh toán", DueText(payment))],
            OwnerLinks(booking, customer, [new Link("Thanh toán phần còn lại", BookingUrl(booking, frontendBaseUrl))]),
            OverdueRule));
    }

    /// <summary>The last moment shown is the end of the due day; balance_due_at is the start of the next one.</summary>
    private static string DueText(BookingPaymentDto payment) =>
        payment.BalanceDueAt is { } due
            ? "hết ngày " + VietnamClock.ToVietnamDate(due).AddDays(-1).ToString("dd/MM/yyyy", Vietnamese)
            : "";
}
