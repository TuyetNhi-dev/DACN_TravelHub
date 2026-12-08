using System.Text.Json.Serialization;
using TravelHub.Api.Common.Errors;

namespace TravelHub.Api.Features.Payments;

/// <summary>VNPAY reads exactly "RspCode" and "Message", so the names are fixed instead of camelCase.</summary>
public sealed record VnPayIpnResponse(
    [property: JsonPropertyName("RspCode")] string RspCode,
    [property: JsonPropertyName("Message")] string Message);

/// <param name="Status">One of <see cref="VnPayReturnStatus"/>.</param>
/// <param name="BookingId">Null when the callback matched no booking.</param>
public sealed record VnPayReturnDto(string Status, string? BookingId, string Message);

public static class VnPayReturnStatus
{
    public const string Paid = "paid";
    public const string Failed = "failed";
    public const string RefundNeeded = "refund_needed";
}

/// <summary>Translates a callback outcome for VNPAY's server (IPN) and for the customer's browser (return).</summary>
public static class VnPayResponses
{
    public const string InvalidSignatureCode = "vnpay_invalid_signature";

    // Codes from the VNPAY IPN spec. Anything other than 00/02 makes VNPAY retry the IPN.
    public static VnPayIpnResponse ToIpn(VnPayConfirmOutcome outcome) => outcome switch
    {
        VnPayConfirmOutcome.InvalidSignature => new("97", "Invalid signature"),
        VnPayConfirmOutcome.BookingNotFound => new("01", "Order not found"),
        VnPayConfirmOutcome.AmountMismatch => new("04", "Invalid amount"),
        VnPayConfirmOutcome.AlreadyProcessed or VnPayConfirmOutcome.BookingNotPayable =>
            new("02", "Order already confirmed"),
        _ => new("00", "Confirm Success"),
    };

    public static VnPayReturnDto ToReturn(VnPayConfirmResult result) => result.Outcome switch
    {
        VnPayConfirmOutcome.InvalidSignature => throw new ApiException(StatusCodes.Status400BadRequest,
            "Kết quả thanh toán không hợp lệ.", InvalidSignatureCode),
        VnPayConfirmOutcome.Confirm or VnPayConfirmOutcome.AlreadyProcessed => new(VnPayReturnStatus.Paid,
            result.BookingId, "Thanh toán thành công. Đơn của bạn đã được xác nhận."),
        VnPayConfirmOutcome.RefundNeeded => new(VnPayReturnStatus.RefundNeeded, result.BookingId,
            "SàiHành đã nhận tiền nhưng đơn đã hết thời gian giữ chỗ. Chúng tôi sẽ liên hệ để hoàn tiền."),
        VnPayConfirmOutcome.DuplicatePayment => new(VnPayReturnStatus.RefundNeeded, result.BookingId,
            "Đơn này đã được thanh toán trước đó. SàiHành đã ghi nhận khoản thanh toán trùng và sẽ hoàn lại cho bạn."),
        VnPayConfirmOutcome.PaymentFailed => new(VnPayReturnStatus.Failed, result.BookingId,
            result.FailureReason ?? "Thanh toán không thành công."),
        VnPayConfirmOutcome.AmountMismatch => new(VnPayReturnStatus.Failed, result.BookingId,
            "Số tiền thanh toán không khớp với đơn. Vui lòng liên hệ SàiHành để được hỗ trợ."),
        _ => new(VnPayReturnStatus.Failed, result.BookingId,
            "Không thể xác nhận thanh toán cho đơn này. Vui lòng liên hệ SàiHành để được hỗ trợ."),
    };
}
