using TravelHub.Api.Features.AdminAssistant;
using TravelHub.Api.Features.AdminAssistant.Tools;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Payments;

namespace TravelHub.Api.Tests;

/// <summary>
/// What a deposit order asks for now, and how a VNPAY callback for it is decided: the deposit while the seats are
/// held, the balance once confirmed, a mismatch refused, a second charge for a paid order queued for refund.
/// </summary>
public sealed class DepositPaymentTests
{
    private static readonly DateTime Now = new(2027, 1, 1, 3, 0, 0, DateTimeKind.Utc);

    private static LockedItem Item(string status, string plan = PaymentPlan.Deposit, decimal balance = 0) =>
        new(1, 2, 3, null, ServiceType.Tour, status, 4, 2, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 3),
            Now.AddMinutes(10), 10_000_000m, PaymentPlan: plan,
            DepositAmount: plan == PaymentPlan.Deposit ? 5_000_000m : null, BalanceDue: balance,
            BalanceDueAt: balance > 0 ? Now.AddDays(20) : null);

    [Fact]
    public void A_held_deposit_order_asks_for_the_deposit_and_a_held_full_order_for_the_total()
    {
        Assert.Equal((5_000_000m, PaymentPurpose.Deposit), DepositRules.AmountDue(Item(BookingItemStatus.Pending)));
        Assert.Equal((10_000_000m, PaymentPurpose.Full),
            DepositRules.AmountDue(Item(BookingItemStatus.Pending, PaymentPlan.Full)));
    }

    [Fact]
    public void A_confirmed_deposit_order_asks_for_the_balance_and_a_settled_one_for_nothing()
    {
        Assert.Equal((5_000_000m, PaymentPurpose.Balance),
            DepositRules.AmountDue(Item(BookingItemStatus.Confirmed, balance: 5_000_000m)));
        Assert.Null(DepositRules.AmountDue(Item(BookingItemStatus.Confirmed)));
        Assert.Null(DepositRules.AmountDue(Item(BookingItemStatus.Cancelled, balance: 5_000_000m)));
    }

    [Fact]
    public void The_deposit_callback_confirms_only_with_the_deposit_amount()
    {
        Assert.Equal(VnPayConfirmOutcome.Confirm,
            VnPayConfirmDecision.Evaluate(Item(BookingItemStatus.Pending), 5_000_000, alreadyProcessed: false));
        Assert.Equal(VnPayConfirmOutcome.AmountMismatch,
            VnPayConfirmDecision.Evaluate(Item(BookingItemStatus.Pending), 10_000_000, alreadyProcessed: false));
    }

    [Fact]
    public void The_balance_callback_is_checked_against_the_balance_and_recorded_once()
    {
        var owing = Item(BookingItemStatus.Confirmed, balance: 5_000_000m);
        Assert.Equal(VnPayConfirmOutcome.ConfirmBalance, VnPayConfirmDecision.Evaluate(owing, 5_000_000, false));
        Assert.Equal(VnPayConfirmOutcome.AmountMismatch, VnPayConfirmDecision.Evaluate(owing, 4_999_000, false));
        // The same TxnRef again (IPN retry, return page after the IPN): replayed, never recorded twice.
        Assert.Equal(VnPayConfirmOutcome.AlreadyProcessed, VnPayConfirmDecision.Evaluate(owing, 5_000_000, true));
        // Paid in full already (another tab paid the balance): this charge goes back to the customer.
        Assert.Equal(VnPayConfirmOutcome.DuplicatePayment,
            VnPayConfirmDecision.Evaluate(Item(BookingItemStatus.Confirmed), 5_000_000, false));
    }

    [Fact]
    public void The_balance_can_be_paid_until_it_falls_due()
    {
        var owing = Item(BookingItemStatus.Confirmed, balance: 5_000_000m);
        Assert.True(DepositRules.CanPayBalance(owing.Status, owing.BalanceDue, owing.BalanceDueAt, Now));
        Assert.False(DepositRules.CanPayBalance(owing.Status, owing.BalanceDue, owing.BalanceDueAt, Now.AddDays(21)));
        Assert.False(DepositRules.CanPayBalance(BookingItemStatus.Confirmed, 0, null, Now));
        Assert.True(DepositRules.IsBalanceOverdue(owing.Status, owing.BalanceDue, owing.BalanceDueAt, Now.AddDays(20)));
    }

    [Fact]
    public void The_assistant_order_summary_says_what_was_paid_and_what_is_left()
    {
        var facts = new BookingFacts("5", "SH5", ServiceType.Tour, BookingItemStatus.Confirmed, "Tour Huế", null,
            new DateOnly(2027, 2, 1), 10_000_000m, Now, null, null, "open", Now, "Khách",
            new Dictionary<string, int> { ["adult"] = 2 }, [], [], PaymentPlan.Deposit, 5_000_000m, 5_000_000m,
            new DateTime(2027, 1, 25, 17, 0, 0, DateTimeKind.Utc));
        var text = AdminDraftRules.BookingSummary(facts);

        Assert.Contains("đã trả 5.000.000 ₫, còn lại 5.000.000 ₫", text);
        Assert.Contains("thanh toán phần còn lại 5.000.000 ₫ trước 00:00 26/01/2027", text);
    }
}
