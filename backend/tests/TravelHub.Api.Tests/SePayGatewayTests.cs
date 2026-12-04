using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Payments;

namespace TravelHub.Api.Tests;

public sealed class SePayGatewayTests
{
    private const string FakeMerchantSecret = "test-merchant-secret";
    private const string FakeIpnSecret = "test-ipn-secret";

    [Fact]
    public void CheckoutFields_AreSignedInSePayFieldOrderAndUseSandboxValues()
    {
        var gateway = new SePayPaymentGateway(Options.Create(new SePayOptions
        {
            MerchantId = "merchant-test",
            MerchantSecretKey = FakeMerchantSecret,
            IpNSecretKey = FakeIpnSecret,
        }));

        var fields = gateway.CreateCheckoutFields("SH260101ABC", 250_000, "Thanh toan don SH260101ABC");
        // Written out by hand in the order of SePay's docs, so a reordering in the code cannot pass this test.
        const string documented = "order_amount=250000,merchant=merchant-test,currency=VND,operation=PURCHASE,"
            + "order_description=Thanh toan don SH260101ABC,order_invoice_number=SH260101ABC,"
            + "success_url=http://localhost:3000/payment/result?provider=sepay,"
            + "error_url=http://localhost:3000/payment/result?provider=sepay&status=failed,"
            + "cancel_url=http://localhost:3000/payment/result?provider=sepay&status=cancelled";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(FakeMerchantSecret));
        var expected = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(documented)));

        Assert.Equal(documented, SePayPaymentGateway.SignedPayload(fields));
        Assert.Equal(expected, fields["signature"]);
        Assert.False(fields.ContainsKey("payment_method"));
        Assert.Equal("250000", fields["order_amount"]);
        Assert.Equal("SH260101ABC", fields["order_invoice_number"]);
    }

    [Fact]
    public void IpnSecret_UsesExactConstantTimeComparedValue()
    {
        var gateway = new SePayPaymentGateway(Options.Create(new SePayOptions
        {
            MerchantId = "merchant-test",
            MerchantSecretKey = FakeMerchantSecret,
            IpNSecretKey = FakeIpnSecret,
        }));

        Assert.True(gateway.IsValidIpnSecret(FakeIpnSecret));
        Assert.False(gateway.IsValidIpnSecret("wrong-secret"));
        Assert.False(gateway.IsValidIpnSecret(null));
    }

    private static SePayIpnRequest Ipn(string notice = "ORDER_PAID", string orderAmount = "100000.00",
        string paidAmount = "100000", string status = "APPROVED") =>
        new(1_765_000_000, notice, new SePayOrder("CAPTURED", "VND", orderAmount, "SH260101ABC"),
            new SePayTransaction(status, "PAYMENT", "TXN-1", paidAmount, "VND", "CARD"));

    [Fact]
    public void Only_a_captured_approved_payment_with_matching_amounts_counts_as_paid()
    {
        Assert.True(Ipn().IsPaidInVnd);
        Assert.Equal(100_000, Ipn().Amount);
        Assert.Equal("CARD", Ipn().Metadata()["paymentMethod"]);
        Assert.False(Ipn(notice: "TRANSACTION_VOID").IsPaidInVnd);
        Assert.False(Ipn(status: "DECLINED").IsPaidInVnd);
        Assert.False(Ipn(paidAmount: "90000").IsPaidInVnd);
        Assert.False(Ipn(orderAmount: "100000.50", paidAmount: "100000.50").IsPaidInVnd);
    }
}
