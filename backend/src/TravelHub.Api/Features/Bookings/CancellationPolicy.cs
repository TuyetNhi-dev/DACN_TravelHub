using TravelHub.Api.Configuration;

namespace TravelHub.Api.Features.Bookings;

/// <param name="DaysBeforeDeparture">Vietnamese calendar days from today to the departure date.</param>
/// <param name="NonRefundable">Promotional departure: cancelling is allowed but refunds nothing.</param>
public sealed record CancellationQuoteDto(int DaysBeforeDeparture, int FeePercent, decimal Fee, decimal RefundAmount,
    bool NonRefundable);

public sealed record CancellationTierDto(int MinDaysBefore, int FeePercent);

/// <summary>After a change of the order: money back, and what is still owed (never both).</summary>
public sealed record SettlementDto(decimal Refund, decimal Balance);

/// <summary>
/// Fee for a customer cancelling a paid tour. Pure, so the quote shown before cancelling and the amount refunded
/// come from the same rule.
/// </summary>
public static class CancellationPolicy
{
    private const int FullFee = 100;

    /// <summary>An order paid in full: the value cancelled is what was paid.</summary>
    /// <param name="tiers">Ordered from the furthest departure (see BookingOptions.EffectiveCancellationTiers).</param>
    public static CancellationQuoteDto Quote(decimal paid, DateOnly departure, DateOnly today, bool nonRefundable,
        IReadOnlyList<CancellationTier> tiers) => Quote(paid, paid, departure, today, nonRefundable, tiers);

    /// <summary>
    /// Cancelling a whole order: the fee is the tier percent of the tour value (<paramref name="value"/>, the order
    /// total), the refund is what was paid over the fee, and nothing more is asked when the deposit does not cover the
    /// fee. Paid in full (paid = value) this is the rule as it always was.
    /// </summary>
    /// <param name="paid">What the customer paid toward the order: total − balance still owed.</param>
    public static CancellationQuoteDto Quote(decimal value, decimal paid, DateOnly departure, DateOnly today,
        bool nonRefundable, IReadOnlyList<CancellationTier> tiers)
    {
        var days = departure.DayNumber - today.DayNumber;
        // Days left below every tier means the trip is too close to refund anything.
        var percent = nonRefundable
            ? FullFee
            : tiers.FirstOrDefault(tier => days >= tier.MinDaysBefore)?.FeePercent ?? FullFee;
        var fee = Math.Round(value * percent / FullFee, 0, MidpointRounding.AwayFromZero);
        return new CancellationQuoteDto(days, percent, fee, Math.Max(0, paid - fee), nonRefundable);
    }

    /// <summary>
    /// Part of an order changes (travellers removed): the customer must pay the new total plus the fee; more paid is
    /// refunded, less is still owed.
    /// </summary>
    public static SettlementDto Settle(decimal fee, decimal newTotal, decimal paid)
    {
        var owes = newTotal + fee;
        return new SettlementDto(Math.Max(0, paid - owes), Math.Max(0, owes - paid));
    }

    /// <summary>What a customer has paid toward the order's current value: the total less what is still owed (the
    /// fees kept by earlier changes are not part of it).</summary>
    public static decimal PaidTowardOrder(decimal total, decimal balanceDue) => total - balanceDue;

    /// <summary>Every order settles against its value after changes (bookings.order_value: travellers removed, new
    /// date); untouched orders against the booked total. Fees kept by earlier changes are not part of it, so a later
    /// cancellation never hands them back nor refunds more than was collected.</summary>
    public static decimal SettlementValue(decimal total, decimal? orderValue) => orderValue ?? total;

    public static string RefundReason(CancellationQuoteDto quote) => quote.NonRefundable
        ? "Khách hủy đơn giá ưu đãi (không hoàn tiền)"
        : $"Khách hủy trước {quote.DaysBeforeDeparture} ngày, phí {quote.FeePercent}%";
}
