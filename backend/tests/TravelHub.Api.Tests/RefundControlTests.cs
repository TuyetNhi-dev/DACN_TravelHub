using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.Bookings;

namespace TravelHub.Api.Tests;

/// <summary>
/// A failed refund can be created again (linked to the old one) without refunding more than was paid, and a
/// refund that waives part of the fee table needs a second person to mark it refunded.
/// </summary>
public sealed class RefundControlTests
{
    private const ulong Creator = 7;
    private const ulong Other = 9;

    [Fact]
    public void A_refund_above_the_fee_table_created_by_staff_needs_another_approver()
    {
        Assert.True(RefundApprovalRules.NeedsSecondPerson(1_000_000m, 700_000m, Creator));
        // No fee table applies (hotels, flights): staff chose the amount, so it is checked too.
        Assert.True(RefundApprovalRules.NeedsSecondPerson(500_000m, null, Creator));
    }

    [Fact]
    public void A_refund_matching_the_fee_table_or_created_by_the_system_keeps_the_old_flow()
    {
        Assert.False(RefundApprovalRules.NeedsSecondPerson(700_000m, 700_000m, Creator));
        Assert.False(RefundApprovalRules.NeedsSecondPerson(1_000_000m, 700_000m, null));
    }

    [Fact]
    public void The_creator_of_a_waived_refund_cannot_mark_it_refunded()
    {
        var error = Assert.Throws<ApiException>(() =>
            RefundApprovalRules.EnsureCanMarkRefunded(1_000_000m, 700_000m, Creator, Creator));
        Assert.Equal(403, error.StatusCode);
        Assert.Contains("khác người tạo", error.Message);
        RefundApprovalRules.EnsureCanMarkRefunded(1_000_000m, 700_000m, Creator, Other);
        RefundApprovalRules.EnsureCanMarkRefunded(700_000m, 700_000m, Creator, Creator);
    }

    [Theory]
    [InlineData(1_000_000, 0, 1_000_000, true)]
    [InlineData(1_000_000, 300_000, 700_000, true)]
    [InlineData(1_000_000, 300_000, 700_001, false)]
    [InlineData(1_000_000, 1_000_000, 1, false)]
    public void Refunds_of_one_payment_never_exceed_what_was_paid(decimal paid, decimal alreadyOwed, decimal amount,
        bool allowed)
    {
        if (allowed) RefundApprovalRules.EnsureWithinPayment(paid, alreadyOwed, amount);
        else Assert.Equal(409, Assert.Throws<ApiException>(() =>
            RefundApprovalRules.EnsureWithinPayment(paid, alreadyOwed, amount)).StatusCode);
    }
}
