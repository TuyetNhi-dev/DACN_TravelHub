using TravelHub.Api.Common.Errors;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Admin.Bookings;

/// <summary>The order's travellers and what it cost before discount (bookings.subtotal) and the discount.</summary>
public sealed record DateChangeParty(int Adults, int Children, int Infants, decimal Subtotal, decimal Discount);

/// <summary>Fares of a candidate departure; null child fare = adult fare, null infant fare = no infants.</summary>
public sealed record DateChangeFares(decimal Adult, decimal? Child, decimal? Infant);

/// <param name="Refusal">Why this departure cannot be chosen (shown greyed out); null when it can.</param>
/// <param name="Balance">Still owed after the change (deposit orders only; a paid-in-full order never owes more).</param>
public sealed record DateChangeOption(bool Allowed, string? Refusal, decimal NewPrice, decimal Fee, decimal Refund,
    decimal Balance = 0);

/// <summary>
/// Pure rules of "Đổi ngày khởi hành" (plan-biz-6, 6c, decided options): same tour, a departure costing the same or
/// less for the same travellers, a fee by days left (BookingOptions.DateChangeTiers) and the refund left over.
/// </summary>
public static class DateChangeRules
{
    public const string MoreExpensive = "Lịch này giá cao hơn: vui lòng hủy và đặt lại.";
    private const int FullPercent = 100;

    /// <summary>Fee percent by days left before the current departure; 409 under the lowest tier.</summary>
    public static int FeePercent(DateOnly currentDeparture, DateOnly today, IReadOnlyList<CancellationTier> tiers)
    {
        var days = currentDeparture.DayNumber - today.DayNumber;
        return tiers.FirstOrDefault(tier => days >= tier.MinDaysBefore)?.FeePercent
            ?? throw ApiException.Conflict(
                $"Còn dưới {tiers.Min(tier => tier.MinDaysBefore)} ngày trước khởi hành: không đổi ngày được.");
    }

    /// <summary>The same travellers at the new fares, with the order's discount share (as when booked).</summary>
    public static decimal NewPrice(DateChangeParty party, DateChangeFares fares)
    {
        var gross = party.Adults * fares.Adult + party.Children * (fares.Child ?? fares.Adult)
            + party.Infants * (fares.Infant ?? 0);
        var share = party.Subtotal > 0
            ? Math.Round(gross * party.Discount / party.Subtotal, 0, MidpointRounding.AwayFromZero)
            : 0;
        return gross - share;
    }

    /// <summary>
    /// A paid-in-full order (nothing owed) keeps the rule of 6c exactly: fee on what was paid, the refund left over,
    /// never a charge. A deposit order follows the shared formula: fee on the order value, the customer owes the new
    /// price plus the fee; more paid is refunded, less is owed.
    /// </summary>
    public static DateChangeOption Evaluate(DateChangeParty party, DateChangeFares fares, decimal paidLeft,
        int feePercent, decimal orderTotal, decimal balanceDue)
    {
        if (balanceDue <= 0) return Evaluate(party, fares, paidLeft, feePercent);
        if (party.Infants > 0 && fares.Infant is null)
            return new DateChangeOption(false, "Lịch này không nhận em bé.", 0, 0, 0);
        var price = NewPrice(party, fares);
        if (price > orderTotal) return new DateChangeOption(false, MoreExpensive, price, 0, 0);
        var fee = Math.Round(orderTotal * feePercent / FullPercent, 0, MidpointRounding.AwayFromZero);
        var settled = CancellationPolicy.Settle(fee, price,
            CancellationPolicy.PaidTowardOrder(orderTotal, balanceDue));
        return new DateChangeOption(true, null, price, fee, settled.Refund, settled.Balance);
    }

    /// <param name="paidLeft">What the order paid less refunds already owed (a partial cancellation, say).</param>
    public static DateChangeOption Evaluate(DateChangeParty party, DateChangeFares fares, decimal paidLeft,
        int feePercent)
    {
        if (party.Infants > 0 && fares.Infant is null)
            return new DateChangeOption(false, "Lịch này không nhận em bé.", 0, 0, 0);
        var price = NewPrice(party, fares);
        if (price > paidLeft) return new DateChangeOption(false, MoreExpensive, price, 0, 0);
        var fee = Math.Round(paidLeft * feePercent / FullPercent, 0, MidpointRounding.AwayFromZero);
        return new DateChangeOption(true, null, price, fee, Math.Max(0, paidLeft - price - fee));
    }
}
