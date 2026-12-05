using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Admin.Bookings;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Tests;

/// <summary>ROADMAP 7.2: a manager closes a pending VNPAY refund by hand.</summary>
public sealed class RefundResolutionTests
{
    [Fact]
    public void Refunded_needs_the_vnpay_refund_code()
    {
        var resolution = RefundResolutionRules.Validate(new ResolveRefundRequest(" succeeded ", " VNP-889 ", "x"));

        Assert.Equal(new RefundResolution(RefundStatus.Succeeded, "VNP-889", null), resolution);
        var error = Assert.Throws<ApiValidationException>(() =>
            RefundResolutionRules.Validate(new ResolveRefundRequest(RefundStatus.Succeeded, "  ", null)));
        Assert.Equal(["providerRefundId"], error.Errors.Keys);
    }

    [Fact]
    public void Failed_needs_a_reason_and_keeps_no_code()
    {
        var resolution = RefundResolutionRules.Validate(
            new ResolveRefundRequest(RefundStatus.Failed, "VNP-1", " Thẻ khách đã đóng "));

        Assert.Equal(new RefundResolution(RefundStatus.Failed, null, "Thẻ khách đã đóng"), resolution);
        var error = Assert.Throws<ApiValidationException>(() =>
            RefundResolutionRules.Validate(new ResolveRefundRequest(RefundStatus.Failed, null, "")));
        Assert.Equal(["reason"], error.Errors.Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("pending")]
    [InlineData("refunded")]
    public void Only_succeeded_or_failed_close_a_refund(string? outcome)
    {
        var error = Assert.Throws<ApiValidationException>(() =>
            RefundResolutionRules.Validate(new ResolveRefundRequest(outcome, "VNP-1", "lý do")));

        Assert.Equal(["outcome"], error.Errors.Keys);
    }

    [Fact]
    public void Codes_and_reasons_have_length_limits()
    {
        var longCode = new string('A', RefundResolutionRules.MaxProviderRefundIdLength + 1);
        var longReason = new string('x', RefundResolutionRules.MaxReasonLength + 1);

        Assert.Throws<ApiValidationException>(() =>
            RefundResolutionRules.Validate(new ResolveRefundRequest(RefundStatus.Succeeded, longCode, null)));
        Assert.Throws<ApiValidationException>(() =>
            RefundResolutionRules.Validate(new ResolveRefundRequest(RefundStatus.Failed, null, longReason)));
    }

    [Fact]
    public void The_audit_summary_names_the_order_amount_and_code_or_reason()
    {
        var done = RefundResolutionRules.Summary("SH1", 1_500_000m,
            new RefundResolution(RefundStatus.Succeeded, "VNP-889", null));
        var failed = RefundResolutionRules.Summary("SH1", 1_500_000m,
            new RefundResolution(RefundStatus.Failed, null, "Thẻ đã đóng"));

        Assert.Equal("Ghi nhận đã hoàn 1.500.000 ₫ cho đơn SH1, mã giao dịch hoàn VNP-889", done);
        Assert.Equal("Ghi nhận hoàn 1.500.000 ₫ cho đơn SH1 thất bại: Thẻ đã đóng", failed);
    }
}
