using System.Globalization;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Admin.Bookings;

public sealed record BookingPaymentDto(string Id, string Provider, decimal Amount, string Status, DateTime? PaidAt,
    DateTime CreatedAt);

/// <summary>One line of "Lịch sử": the order's creation, then every back-office change from audit_logs.</summary>
public sealed record BookingHistoryDto(DateTime At, string ActorName, string Action, string Summary);

public sealed record BookingNoteDto(string Id, string AuthorName, string Text, DateTime CreatedAt);

/// <summary>
/// A refund owed after a cancellation; "pending" means staff still have to refund it on VNPAY. ProviderRefundId is
/// the VNPAY refund transaction a manager entered when marking it refunded.
/// </summary>
/// <param name="NeedsSecondApprover">Above the fee table (or no table): its creator cannot mark it refunded.</param>
/// <param name="CanRetry">Failed and not created again yet: a manager may create it again.</param>
public sealed record BookingRefundDto(string Id, decimal Amount, string Status, string? Reason, DateTime CreatedAt,
    string? ProviderRefundId = null, string? CreatedByName = null, string? ResolvedByName = null,
    string? RetryOfId = null, bool NeedsSecondApprover = false, bool CanRetry = false);

public sealed record BookingActivityDto(IReadOnlyList<BookingPaymentDto> Payments,
    IReadOnlyList<BookingHistoryDto> History, IReadOnlyList<BookingNoteDto> Notes,
    IReadOnlyList<BookingRefundDto> Refunds);

public sealed record BookingNoteRequest(string? Text);

/// <summary>Internal notes are for staff only and never shown to the customer.</summary>
public static class BookingNoteRules
{
    public const int MaxLength = 1000;
    public const string CreatedAction = "booking.created";

    public static string Validate(BookingNoteRequest request)
    {
        var text = request.Text?.Trim() ?? "";
        var errors = new ValidationErrors();
        errors.AddIf(text.Length == 0, "text", "Vui lòng nhập nội dung ghi chú.");
        errors.AddIf(text.Length > MaxLength, "text", $"Ghi chú tối đa {MaxLength} ký tự.");
        errors.ThrowIfAny();
        return text;
    }

    /// <summary>Puts the creation first so the history reads from the beginning of the order.</summary>
    public static IReadOnlyList<BookingHistoryDto> History(DateTime createdAt, string customerName,
        IEnumerable<BookingHistoryDto> changes) =>
        [new BookingHistoryDto(createdAt, customerName, CreatedAction, "Khách tạo đơn"), ..changes.OrderBy(h => h.At)];
}

/// <summary>Body of POST /api/admin/bookings/{id}/refunds/{refundId}/resolve.</summary>
public sealed record ResolveRefundRequest(string? Outcome, string? ProviderRefundId, string? Reason);

public sealed record RefundResolution(string Status, string? ProviderRefundId, string? FailureReason);

/// <summary>
/// Closing a pending VNPAY refund by hand: "succeeded" needs the refund transaction code from the VNPAY portal,
/// "failed" needs the reason. Both are final.
/// </summary>
public static class RefundResolutionRules
{
    public const int MaxProviderRefundIdLength = 160;
    public const int MaxReasonLength = 500;

    public static RefundResolution Validate(ResolveRefundRequest request)
    {
        var outcome = request.Outcome?.Trim();
        var code = request.ProviderRefundId?.Trim() ?? "";
        var reason = request.Reason?.Trim() ?? "";
        var errors = new ValidationErrors();
        errors.AddIf(outcome is not (RefundStatus.Succeeded or RefundStatus.Failed), "outcome",
            "Chọn \"Đã hoàn\" hoặc \"Hoàn thất bại\".");
        if (outcome == RefundStatus.Succeeded)
            errors.AddIf(code.Length is 0 or > MaxProviderRefundIdLength, "providerRefundId",
                $"Nhập mã giao dịch hoàn trên cổng VNPAY (tối đa {MaxProviderRefundIdLength} ký tự).");
        if (outcome == RefundStatus.Failed)
            errors.AddIf(reason.Length is 0 or > MaxReasonLength, "reason",
                $"Nhập lý do hoàn thất bại (tối đa {MaxReasonLength} ký tự).");
        errors.ThrowIfAny();
        return outcome == RefundStatus.Succeeded
            ? new RefundResolution(RefundStatus.Succeeded, code, null)
            : new RefundResolution(RefundStatus.Failed, null, reason);
    }

    public static string RetrySummary(string bookingCode, decimal amount, ulong oldRefundId) =>
        $"Tạo lại khoản hoàn {amount.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"))} ₫ cho đơn {bookingCode} "
        + $"(khoản #{oldRefundId} thất bại)";

    /// <summary>Audit summary; the failure reason lives here, so the cancellation reason on the refund stays.</summary>
    public static string Summary(string bookingCode, decimal amount, RefundResolution resolution)
    {
        var money = amount.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " ₫";
        return resolution.Status == RefundStatus.Succeeded
            ? $"Ghi nhận đã hoàn {money} cho đơn {bookingCode}, mã giao dịch hoàn {resolution.ProviderRefundId}"
            : $"Ghi nhận hoàn {money} cho đơn {bookingCode} thất bại: {resolution.FailureReason}";
    }
}
