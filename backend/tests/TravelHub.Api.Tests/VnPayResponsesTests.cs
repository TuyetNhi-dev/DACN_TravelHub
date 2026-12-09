using Microsoft.AspNetCore.Http;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Payments;

namespace TravelHub.Api.Tests;

/// <summary>Maps callback outcomes to VNPAY IPN codes and to the customer-facing return result.</summary>
public sealed class VnPayResponsesTests
{
    [Theory]
    [InlineData(VnPayConfirmOutcome.Confirm, "00")]
    [InlineData(VnPayConfirmOutcome.PaymentFailed, "00")]
    [InlineData(VnPayConfirmOutcome.RefundNeeded, "00")]
    [InlineData(VnPayConfirmOutcome.DuplicatePayment, "00")]
    [InlineData(VnPayConfirmOutcome.AlreadyProcessed, "02")]
    [InlineData(VnPayConfirmOutcome.BookingNotPayable, "02")]
    [InlineData(VnPayConfirmOutcome.BookingNotFound, "01")]
    [InlineData(VnPayConfirmOutcome.AmountMismatch, "04")]
    [InlineData(VnPayConfirmOutcome.InvalidSignature, "97")]
    public void ToIpn_uses_vnpay_codes(VnPayConfirmOutcome outcome, string expectedCode)
    {
        Assert.Equal(expectedCode, VnPayResponses.ToIpn(outcome).RspCode);
    }

    [Theory]
    [InlineData(VnPayConfirmOutcome.Confirm, VnPayReturnStatus.Paid)]
    [InlineData(VnPayConfirmOutcome.AlreadyProcessed, VnPayReturnStatus.Paid)]
    [InlineData(VnPayConfirmOutcome.RefundNeeded, VnPayReturnStatus.RefundNeeded)]
    [InlineData(VnPayConfirmOutcome.DuplicatePayment, VnPayReturnStatus.RefundNeeded)]
    [InlineData(VnPayConfirmOutcome.PaymentFailed, VnPayReturnStatus.Failed)]
    [InlineData(VnPayConfirmOutcome.AmountMismatch, VnPayReturnStatus.Failed)]
    [InlineData(VnPayConfirmOutcome.BookingNotFound, VnPayReturnStatus.Failed)]
    [InlineData(VnPayConfirmOutcome.BookingNotPayable, VnPayReturnStatus.Failed)]
    public void ToReturn_maps_outcome_to_status(VnPayConfirmOutcome outcome, string expectedStatus)
    {
        var dto = VnPayResponses.ToReturn(new VnPayConfirmResult(outcome, null, "7"));

        Assert.Equal(expectedStatus, dto.Status);
        Assert.Equal("7", dto.BookingId);
    }

    [Fact]
    public void ToReturn_shows_vnpay_reason_when_payment_failed()
    {
        var dto = VnPayResponses.ToReturn(
            new VnPayConfirmResult(VnPayConfirmOutcome.PaymentFailed, null, "7", "Khách hàng hủy giao dịch."));

        Assert.Equal("Khách hàng hủy giao dịch.", dto.Message);
    }

    [Fact]
    public void ToReturn_rejects_invalid_signature_with_400()
    {
        var error = Assert.Throws<ApiException>(() =>
            VnPayResponses.ToReturn(new VnPayConfirmResult(VnPayConfirmOutcome.InvalidSignature, null)));

        Assert.Equal(StatusCodes.Status400BadRequest, error.StatusCode);
    }

    [Fact]
    public void A_partner_quote_without_a_hold_deadline_gets_409_not_a_crash()
    {
        var error = Assert.Throws<ApiException>(() => BookingPaymentService.VnPayDeadline(null));
        Assert.Equal(StatusCodes.Status409Conflict, error.StatusCode);
        var deadline = new DateTime(2026, 12, 9, 8, 10, 0, DateTimeKind.Utc);
        Assert.Equal(deadline, BookingPaymentService.VnPayDeadline(deadline));
    }
}
