using TravelHub.Api.Configuration;

namespace TravelHub.Api.Features.Bookings;

/// <param name="DaysBeforeDeparture">Vietnamese calendar days from today to the departure date.</param>
/// <param name="NonRefundable">Promotional departure: cancelling is allowed but refunds nothing.</param>
public sealed record CancellationQuoteDto(int DaysBeforeDeparture, int FeePercent, decimal Fee, decimal RefundAmount,
    bool NonRefundable);

public sealed record CancellationTierDto(int MinDaysBefore, int FeePercent);

/// <summary>
/// Fee for a customer cancelling a paid tour. Pure, so the quote shown before cancelling and the amount refunded
/// come from the same rule.
/// </summary>
public static class CancellationPolicy
{
    private const int FullFee = 100;

    /// <param name="tiers">Ordered from the furthest departure (see BookingOptions.EffectiveCancellationTiers).</param>
    public static CancellationQuoteDto Quote(decimal paid, DateOnly departure, DateOnly today, bool nonRefundable,
        IReadOnlyList<CancellationTier> tiers)
    {
        var days = departure.DayNumber - today.DayNumber;
        // Days left below every tier means the trip is too close to refund anything.
        var percent = nonRefundable
            ? FullFee
            : tiers.FirstOrDefault(tier => days >= tier.MinDaysBefore)?.FeePercent ?? FullFee;
        var fee = Math.Round(paid * percent / FullFee, 0, MidpointRounding.AwayFromZero);
        return new CancellationQuoteDto(days, percent, fee, paid - fee, nonRefundable);
    }

    public static string RefundReason(CancellationQuoteDto quote) => quote.NonRefundable
        ? "Khách hủy đơn giá ưu đãi (không hoàn tiền)"
        : $"Khách hủy trước {quote.DaysBeforeDeparture} ngày, phí {quote.FeePercent}%";
}
