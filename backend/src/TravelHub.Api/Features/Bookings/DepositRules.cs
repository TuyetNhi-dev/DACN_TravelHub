using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Configuration;

namespace TravelHub.Api.Features.Bookings;

/// <summary>
/// "Đặt cọc" for tour orders: who may pay a deposit, how much, and when the rest is due. Pure; days are Vietnam
/// calendar days, counted like CancellationPolicy (departure − today).
/// </summary>
public static class DepositRules
{
    private const decimal RoundTo = 1_000m;
    private const int FullPercent = 100;

    /// <summary>Tours only, at least MinDaysBeforeDeparture days ahead, never a non-refundable promotional date.
    /// </summary>
    public static bool IsAllowed(DepositOptions options, string serviceType, DateOnly departure, DateOnly today,
        bool nonRefundable) => Refusal(options, serviceType, departure, today, nonRefundable) is null;

    public static string? Refusal(DepositOptions options, string serviceType, DateOnly departure, DateOnly today,
        bool nonRefundable)
    {
        if (!options.Enabled || serviceType != ServiceType.Tour) return "Đơn này chỉ thanh toán toàn bộ.";
        if (nonRefundable) return "Ngày khởi hành giá ưu đãi không hoàn tiền: vui lòng thanh toán toàn bộ.";
        return departure.DayNumber - today.DayNumber >= options.MinDaysBeforeDeparture ? null
            : $"Còn dưới {options.MinDaysBeforeDeparture} ngày trước khởi hành: vui lòng thanh toán toàn bộ.";
    }

    /// <summary>The plan the customer asked for, or 400 when a deposit is asked for but not allowed.</summary>
    public static string Plan(string? asked, DepositOptions options, string serviceType, DateOnly departure,
        DateOnly today, bool nonRefundable)
    {
        if (asked is null or PaymentPlan.Full) return PaymentPlan.Full;
        var refusal = asked == PaymentPlan.Deposit
            ? Refusal(options, serviceType, departure, today, nonRefundable)
            : "Hình thức thanh toán không hợp lệ.";
        if (refusal is not null)
            throw new ApiValidationException(new Dictionary<string, string[]> { ["paymentPlan"] = [refusal] });
        return PaymentPlan.Deposit;
    }

    /// <summary>Percent of the total after discount, rounded up to the next 1.000 đ, never over the total.</summary>
    public static decimal Amount(decimal total, DepositOptions options) =>
        Math.Min(total, Math.Ceiling(total * options.Percent / FullPercent / RoundTo) * RoundTo);

    public static DateOnly DueDay(DateOnly departure, DepositOptions options) =>
        departure.AddDays(-options.BalanceDueDaysBefore);

    /// <summary>The balance may be paid until the end of the due day: overdue from 00:00 the next Vietnam day.</summary>
    public static DateTime DueAtUtc(DateOnly departure, DepositOptions options) =>
        VietnamClock.StartOfDayUtc(OverdueDay(departure, options));

    public static DateOnly OverdueDay(DateOnly departure, DepositOptions options) =>
        DueDay(departure, options).AddDays(1);

    public static DateOnly ReminderDay(DateOnly departure, DepositOptions options) =>
        DueDay(departure, options).AddDays(-options.ReminderDaysBefore);

    /// <summary>A deposit order still owing cannot move to a date under the deposit minimum: pay the rest first.
    /// </summary>
    public static string? DateChangeRefusal(DepositOptions options, DateOnly newDeparture, DateOnly today,
        decimal balanceAfter) =>
        balanceAfter > 0 && newDeparture.DayNumber - today.DayNumber < options.MinDaysBeforeDeparture
            ? $"Lịch mới còn dưới {options.MinDaysBeforeDeparture} ngày mà đơn còn nợ: vui lòng thanh toán phần còn "
              + "lại trước khi đổi ngày."
            : null;

    /// <summary>What the order asks for now: the deposit or the total while seats are held (or a partner order waits
    /// for payment), the balance once a deposit order is confirmed; null when nothing is owed.</summary>
    public static (decimal Amount, string Purpose)? AmountDue(LockedItem item) =>
        AmountDue(item.Status, item.PaymentPlan, item.DepositAmount, item.Total, item.BalanceDue);

    public static (decimal Amount, string Purpose)? AmountDue(string itemStatus, string plan, decimal? depositAmount,
        decimal total, decimal balanceDue) => itemStatus switch
    {
        BookingItemStatus.Pending or BookingItemStatus.AwaitingPayment => plan == PaymentPlan.Deposit
            && depositAmount is { } deposit ? (deposit, PaymentPurpose.Deposit) : (total, PaymentPurpose.Full),
        BookingItemStatus.Confirmed when balanceDue > 0 => (balanceDue, PaymentPurpose.Balance),
        _ => null,
    };

    /// <summary>The offer shown before booking: the deposit and the rest with its last day; null when refused.
    /// </summary>
    public static DepositOfferDto? Offer(DepositOptions options, decimal total, DateOnly departure, DateOnly today,
        bool nonRefundable)
    {
        if (!IsAllowed(options, ServiceType.Tour, departure, today, nonRefundable)) return null;
        var deposit = Amount(total, options);
        return new DepositOfferDto(deposit, total - deposit, DueDay(departure, options));
    }

    /// <summary>Amounts a callback for this order may legitimately carry once nothing is due (late or duplicate
    /// charges, queued for refund): the total, or for a deposit order the deposit and the first balance too.</summary>
    public static IReadOnlySet<decimal> ChargeableAmounts(LockedItem item) =>
        item.PaymentPlan == PaymentPlan.Deposit && item.DepositAmount is { } deposit
            ? new HashSet<decimal> { item.Total, deposit, item.Total - deposit }
            : new HashSet<decimal> { item.Total };

    public static bool CanPayBalance(string itemStatus, decimal balanceDue, DateTime? balanceDueAt, DateTime nowUtc) =>
        itemStatus == BookingItemStatus.Confirmed && balanceDue > 0 && balanceDueAt is { } due && nowUtc < due;

    public static bool IsBalanceOverdue(string itemStatus, decimal balanceDue, DateTime? balanceDueAt,
        DateTime nowUtc) =>
        itemStatus == BookingItemStatus.Confirmed && balanceDue > 0 && balanceDueAt is { } due && nowUtc >= due;
}
