using TravelHub.Api.Common.Errors;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Tests;

/// <summary>
/// "Đặt cọc 50%" and the shared settlement formula (fee on the value cancelled; the customer owes the new total plus
/// the fee; more paid is refunded, less is still owed, nothing more is asked when the whole order is cancelled).
/// A 10.000.000 đ tour and the default fee table, as in the brief.
/// </summary>
public sealed class DepositRulesTests
{
    private const decimal Tour = 10_000_000m;
    private static readonly DateOnly Departure = new(2027, 3, 1);
    private static readonly IReadOnlyList<CancellationTier> Tiers = new BookingOptions().EffectiveCancellationTiers;
    private static readonly DepositOptions Deposit = new();

    private static CancellationQuoteDto Quote(decimal paid, int daysBefore) =>
        CancellationPolicy.Quote(Tour, paid, Departure, Departure.AddDays(-daysBefore), false, Tiers);

    [Theory]
    [InlineData(10_000_000, 20, 1_000_000, 9_000_000)] // paid in full, 20 days before
    [InlineData(5_000_000, 20, 1_000_000, 4_000_000)]  // deposit, 20 days before
    [InlineData(5_000_000, 10, 3_000_000, 2_000_000)]  // deposit, 10 days before
    [InlineData(10_000_000, 5, 5_000_000, 5_000_000)]  // paid in full, 5 days before
    public void The_fee_is_on_the_tour_value_and_the_refund_is_what_was_paid_over_it(decimal paid, int days,
        decimal fee, decimal refund)
    {
        var quote = Quote(paid, days);
        Assert.Equal((fee, refund), (quote.Fee, quote.RefundAmount));
    }

    [Fact]
    public void A_deposit_left_unpaid_past_the_due_day_is_cancelled_with_nothing_back()
    {
        // Due by the end of departure − 7; the job cancels from the next Vietnam day, 6 days before: fee 50%.
        var cancelledOn = DepositRules.OverdueDay(Departure, Deposit);
        Assert.Equal(Departure.AddDays(-6), cancelledOn);
        var quote = CancellationPolicy.Quote(Tour, 5_000_000m, Departure, cancelledOn, false, Tiers);
        Assert.Equal((5_000_000m, 0m), (quote.Fee, quote.RefundAmount));
    }

    [Fact]
    public void Paid_in_full_quotes_are_unchanged_by_the_new_formula()
    {
        foreach (var days in new[] { 30, 15, 14, 8, 7, 4, 3, 1, 0 })
        {
            var before = CancellationPolicy.Quote(Tour, Departure, Departure.AddDays(-days), false, Tiers);
            Assert.Equal(before, Quote(Tour, days));
        }
    }

    [Theory]
    [InlineData(15, false, true)]
    [InlineData(30, false, true)]
    [InlineData(14, false, false)] // under 15 days: pay in full
    [InlineData(30, true, false)]  // non-refundable promotional departure: pay in full
    public void A_deposit_needs_15_days_and_a_refundable_departure(int daysBefore, bool nonRefundable, bool allowed)
    {
        var today = Departure.AddDays(-daysBefore);
        Assert.Equal(allowed, DepositRules.IsAllowed(Deposit, ServiceType.Tour, Departure, today, nonRefundable));
        if (!allowed)
            Assert.NotNull(DepositRules.Refusal(Deposit, ServiceType.Tour, Departure, today, nonRefundable));
    }

    [Fact]
    public void Only_tours_take_a_deposit_and_the_switch_turns_it_off()
    {
        var today = Departure.AddDays(-30);
        Assert.False(DepositRules.IsAllowed(Deposit, ServiceType.Hotel, Departure, today, false));
        Assert.False(DepositRules.IsAllowed(new DepositOptions { Enabled = false }, ServiceType.Tour, Departure, today,
            false));
    }

    [Theory]
    [InlineData(10_000_000, 5_000_000)]
    [InlineData(9_999_999, 5_000_000)] // 4.999.999,5 rounded up to the next 1.000 đ
    [InlineData(1_234_567, 618_000)]   // 617.283,5 → 618.000
    [InlineData(3_000_000, 1_500_000)]
    public void The_deposit_is_half_the_total_rounded_up_to_1000(decimal total, decimal deposit) =>
        Assert.Equal(deposit, DepositRules.Amount(total, Deposit));

    [Fact]
    public void The_balance_is_due_by_the_end_of_departure_minus_7_in_vietnam_and_reminded_2_days_before()
    {
        var departure = new DateOnly(2027, 1, 20);
        Assert.Equal(new DateOnly(2027, 1, 13), DepositRules.DueDay(departure, Deposit));
        // 00:00 on the 14th in Vietnam (UTC+7) is 17:00 UTC on the 13th.
        Assert.Equal(new DateTime(2027, 1, 13, 17, 0, 0, DateTimeKind.Utc), DepositRules.DueAtUtc(departure, Deposit));
        Assert.Equal(new DateOnly(2027, 1, 11), DepositRules.ReminderDay(departure, Deposit));
    }

    [Fact]
    public void Removing_a_traveller_from_a_deposit_order_follows_the_formula()
    {
        // Total 10tr, deposit 5tr paid, a 2tr child removed 20 days before: fee 10% × 2tr = 200.000 đ.
        var fee = CancellationPolicy.Quote(2_000_000m, Departure, Departure.AddDays(-20), false, Tiers).Fee;
        var deposit = CancellationPolicy.Settle(fee, newTotal: 8_000_000m, paid: 5_000_000m);
        Assert.Equal((200_000m, 0m, 3_200_000m), (fee, deposit.Refund, deposit.Balance));
        // Paid in full: 1.800.000 đ back (2tr − fee), nothing owed — as before the change.
        var full = CancellationPolicy.Settle(fee, newTotal: 8_000_000m, paid: Tour);
        Assert.Equal((1_800_000m, 0m), (full.Refund, full.Balance));
    }

    private static readonly DateChangeParty Party = new(2, 0, 0, Tour, 0);

    [Fact]
    public void A_date_change_on_a_deposit_order_owes_the_new_price_plus_the_fee_less_what_was_paid()
    {
        var fares = new DateChangeFares(4_500_000m, null, null); // 9tr for the two adults
        var free = DateChangeRules.Evaluate(Party, fares, paidLeft: 5_000_000m, feePercent: 0, orderTotal: Tour,
            balanceDue: 5_000_000m);
        Assert.Equal((true, 9_000_000m, 0m, 0m, 4_000_000m), (free.Allowed, free.NewPrice, free.Fee, free.Refund,
            free.Balance));
        var tenPercent = DateChangeRules.Evaluate(Party, fares, 5_000_000m, 10, Tour, 5_000_000m);
        Assert.Equal((1_000_000m, 0m, 5_000_000m), (tenPercent.Fee, tenPercent.Refund, tenPercent.Balance));
        var dearer = DateChangeRules.Evaluate(Party, new DateChangeFares(5_500_000m, null, null), 5_000_000m, 0, Tour,
            5_000_000m);
        Assert.Equal(DateChangeRules.MoreExpensive, dearer.Refusal);
    }

    [Fact]
    public void A_paid_in_full_date_change_never_asks_for_more()
    {
        // Same as before the change: the 800.000 đ fee eats the saving, nothing is refunded and nothing owed.
        var same = DateChangeRules.Evaluate(Party, new DateChangeFares(4_000_000m, null, null), 8_000_000m, 10,
            orderTotal: 8_000_000m, balanceDue: 0m);
        var before = DateChangeRules.Evaluate(Party, new DateChangeFares(4_000_000m, null, null), 8_000_000m, 10);
        Assert.Equal(before with { Balance = 0 }, same);
        Assert.Equal(0m, same.Balance);
    }

    [Fact]
    public void A_deposit_order_still_owing_cannot_move_under_15_days()
    {
        var today = new DateOnly(2027, 2, 1);
        Assert.NotNull(DepositRules.DateChangeRefusal(Deposit, today.AddDays(10), today, balanceAfter: 4_000_000m));
        Assert.Null(DepositRules.DateChangeRefusal(Deposit, today.AddDays(10), today, balanceAfter: 0m));
        Assert.Null(DepositRules.DateChangeRefusal(Deposit, today.AddDays(20), today, balanceAfter: 4_000_000m));
    }

    [Fact]
    public void Asking_for_a_deposit_that_is_not_allowed_is_refused()
    {
        var today = Departure.AddDays(-14);
        var error = Assert.Throws<ApiValidationException>(() =>
            DepositRules.Plan(PaymentPlan.Deposit, Deposit, ServiceType.Tour, Departure, today, false));
        Assert.Contains("paymentPlan", error.Errors.Keys);
        Assert.Equal(PaymentPlan.Full, DepositRules.Plan(null, Deposit, ServiceType.Tour, Departure, today, false));
        Assert.Equal(PaymentPlan.Deposit,
            DepositRules.Plan(PaymentPlan.Deposit, Deposit, ServiceType.Tour, Departure, Departure.AddDays(-15), false));
    }

    [Fact]
    public void Cancelling_a_paid_in_full_order_after_removing_a_traveller_never_refunds_more_than_was_collected()
    {
        // 10tr paid in full; a 4tr traveller removed 20 days before: fee 400k, 3,6tr back.
        var first = CancellationPolicy.Quote(4_000_000m, Departure, Departure.AddDays(-20), false, Tiers).Fee;
        var removed = CancellationPolicy.Settle(first, newTotal: 6_000_000m, paid: Tour);
        Assert.Equal((400_000m, 3_600_000m, 0m), (first, removed.Refund, removed.Balance));

        // Then the whole order, 20 days before: fee 10% × 6tr = 600k on the value left; the 400k kept stays kept.
        var value = CancellationPolicy.SettlementValue(Tour, orderValue: 6_000_000m);
        var whole = CancellationPolicy.Quote(value, CancellationPolicy.PaidTowardOrder(value, 0), Departure,
            Departure.AddDays(-20), false, Tiers);
        Assert.Equal((600_000m, 5_400_000m), (whole.Fee, whole.RefundAmount));
        Assert.Equal(9_000_000m, removed.Refund + whole.RefundAmount); // ≤ 10tr collected; 1tr kept = 10% × 10tr
    }
}
