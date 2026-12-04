using System.Globalization;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Admin.Bookings;

/// <param name="RefundAmount">What the customer gets back, in VND.</param>
/// <param name="Reason">Why staff cancel (the customer's call, a waived fee…); kept on the refund and the log.</param>
public sealed record PaidCancelRequest(decimal? RefundAmount, string? Reason);

public sealed record ValidPaidCancel(decimal RefundAmount, string Reason);

/// <summary>
/// Staff cancelling a PAID order for its customer (phone, counter). A tour refunds at least what the fee table
/// gives (CancellationPolicy) and up to everything when the fee is waived; a hotel or flight refunds what the
/// partner's own fee leaves, from nothing to everything. Pure, so every rule is unit-tested.
/// </summary>
public static class PaidCancellationRules
{
    public const int MinReason = 5;
    /// <summary>Leaves room for the prefix in refunds.reason (VARCHAR 500).</summary>
    public const int MaxReason = 400;

    public static ValidPaidCancel Form(PaidCancelRequest request)
    {
        var reason = request.Reason?.Trim() ?? "";
        var errors = new ValidationErrors();
        errors.AddIf(request.RefundAmount is null or < 0, "refundAmount", "Nhập số tiền hoàn (0 nếu không hoàn).");
        errors.AddIf(reason.Length is < MinReason or > MaxReason, "reason",
            $"Lý do cần từ {MinReason} đến {MaxReason} ký tự.");
        errors.ThrowIfAny();
        return new ValidPaidCancel(request.RefundAmount!.Value, reason);
    }

    /// <summary>Only a paid (confirmed) order whose service has not started yet.</summary>
    public static string? Refusal(string itemStatus, DateOnly? startDate, DateOnly today)
    {
        if (itemStatus != BookingItemStatus.Confirmed)
            return "Chỉ dùng cho đơn đã thanh toán. Đơn chưa thanh toán dùng nút \"Hủy đơn\".";
        return startDate is { } start && start > today ? null : "Đã tới ngày sử dụng dịch vụ, không hủy được nữa.";
    }

    /// <summary>The fee table's refund for a tour; nothing is owed by rule for a partner service.</summary>
    public static decimal MinimumRefund(string serviceType, CancellationQuoteDto? tourQuote) =>
        serviceType == ServiceType.Tour ? tourQuote?.RefundAmount ?? 0 : 0;

    public static void CheckAmount(decimal refund, decimal paid, decimal minimum)
    {
        if (refund > paid)
            throw Field($"Số tiền hoàn không vượt quá số khách đã trả ({Money(paid)} đ).");
        if (refund < minimum)
            throw Field($"Tour hoàn ít nhất {Money(minimum)} đ theo bảng phí hủy; "
                + "chỉ được tăng để miễn phí cho khách.");
    }

    public static string RefundReason(string reason) => $"Nhân viên hủy theo yêu cầu khách: {reason}";

    private static string Money(decimal amount) => amount.ToString("#,0", CultureInfo.GetCultureInfo("vi-VN"));

    private static ApiValidationException Field(string message) =>
        new(new Dictionary<string, string[]> { ["refundAmount"] = [message] });
}
