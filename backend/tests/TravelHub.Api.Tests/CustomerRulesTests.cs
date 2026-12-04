using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.Customers;

namespace TravelHub.Api.Tests;

public sealed class CustomerRulesTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("spam")]
    public void A_lock_needs_a_reason_of_at_least_five_characters(string? reason) =>
        Assert.Contains("reason", Assert.Throws<ApiValidationException>(
            () => CustomerRules.Reason(new CustomerLockRequest(reason), required: true)).Errors.Keys);

    [Fact]
    public void An_unlock_may_go_without_a_reason_but_a_given_one_is_checked_and_trimmed()
    {
        Assert.Null(CustomerRules.Reason(new CustomerLockRequest(" "), required: false));
        Assert.Equal("Khách đã xác minh", CustomerRules.Reason(new CustomerLockRequest(" Khách đã xác minh "), false));
        Assert.Throws<ApiValidationException>(() => CustomerRules.Reason(new CustomerLockRequest("ok"), false));
        Assert.Throws<ApiValidationException>(
            () => CustomerRules.Reason(new CustomerLockRequest(new string('x', 501)), true));
    }

    [Fact]
    public void Conflicts_say_which_way_the_change_failed()
    {
        Assert.Contains("đang hoạt động", CustomerRules.LockConflict(locking: true));
        Assert.Contains("không bị khóa", CustomerRules.LockConflict(locking: false));
    }
}
