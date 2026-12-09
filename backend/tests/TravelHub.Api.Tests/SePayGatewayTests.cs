using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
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

        var fields = gateway.CreateCheckoutFields("SH260101ABC", 250_000, "Thanh toan don SH260101ABC", "42");
        // Written out by hand in the order of SePay's docs, so a reordering in the code cannot pass this test.
        const string documented = "order_amount=250000,merchant=merchant-test,currency=VND,operation=PURCHASE,"
            + "order_description=Thanh toan don SH260101ABC,order_invoice_number=SH260101ABC,"
            + "success_url=http://localhost:3000/payment/result?provider=sepay&booking=42,"
            + "error_url=http://localhost:3000/payment/result?provider=sepay&status=failed&booking=42,"
            + "cancel_url=http://localhost:3000/payment/result?provider=sepay&status=cancelled&booking=42";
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
        string paidAmount = "100000", string status = "APPROVED", string? id = "tx-uuid-1") =>
        new(1_765_000_000, notice, new SePayOrder("CAPTURED", "VND", orderAmount, "SH260101ABC"),
            new SePayTransaction(id, status, "PAYMENT", paidAmount, "VND", "CARD", "68ba94ac80123"));

    [Fact]
    public void Only_a_captured_approved_payment_with_matching_amounts_counts_as_paid()
    {
        Assert.True(Ipn().IsPaidInVnd);
        Assert.Equal(100_000, Ipn().Payment.Amount);
        Assert.Equal("CARD", Ipn().Payment.Metadata("ipn")["paymentMethod"]);
        Assert.False(Ipn(notice: "TRANSACTION_VOID").IsPaidInVnd);
        Assert.False(Ipn(status: "DECLINED").IsPaidInVnd);
        Assert.False(Ipn(paidAmount: "90000").IsPaidInVnd);
        Assert.False(Ipn(orderAmount: "100000.50", paidAmount: "100000.50").IsPaidInVnd);
        Assert.True(Ipn(id: null).IsPaidInVnd, "the key is the invoice number, not a transaction id");
    }

    // Shape from developer.sepay.vn "Get Order Details API" (09/12/2026): order fields in data, no transaction_id.
    private static JsonElement OrderDetail(string invoice = "SH260101ABC", string orderStatus = "CAPTURED",
        string transactions = """
            [{ "id": "tx-uuid-0", "payment_method": "CARD", "transaction_type": "PAYMENT",
               "transaction_amount": "100000", "transaction_currency": "VND", "transaction_status": "DECLINED" },
             { "id": "tx-uuid-1", "payment_method": "BANK_TRANSFER", "transaction_type": "PAYMENT",
               "transaction_amount": "100000", "transaction_currency": "VND", "transaction_status": "APPROVED" }]
            """) =>
        JsonDocument.Parse($$"""
            { "data": { "id": "order-uuid", "order_invoice_number": "{{invoice}}", "order_status": "{{orderStatus}}",
              "order_amount": "100000.00", "order_currency": "VND", "transactions": {{transactions}} } }
            """).RootElement;

    [Fact]
    public void Order_detail_gives_the_approved_payment_keyed_like_the_ipn_of_the_same_transaction()
    {
        var payment = SePayOrderClient.PaidPayment(OrderDetail(), "SH260101ABC");

        Assert.NotNull(payment);
        Assert.Equal(100_000, payment.Amount);
        Assert.Equal("BANK_TRANSFER", payment.Metadata("order_detail")["paymentMethod"]);
        // Same key whichever path arrives first, even though the two transaction ids may differ.
        Assert.Equal(Ipn().Payment.IdempotencyKey, payment.IdempotencyKey);
        Assert.Equal("sepay-SH260101ABC", payment.IdempotencyKey);
    }

    [Fact]
    public void Order_detail_without_an_approved_payment_for_the_asked_invoice_gives_nothing()
    {
        Assert.Null(SePayOrderClient.PaidPayment(OrderDetail(orderStatus: "AUTHENTICATION_NOT_NEEDED"),
            "SH260101ABC"));
        Assert.Null(SePayOrderClient.PaidPayment(OrderDetail(transactions: "[]"), "SH260101ABC"));
        Assert.Null(SePayOrderClient.PaidPayment(OrderDetail(invoice: "SH-OTHER"), "SH260101ABC"));
        Assert.Throws<JsonException>(() =>
            SePayOrderClient.PaidPayment(JsonDocument.Parse("{}").RootElement, "SH260101ABC"));
    }

    [Theory]
    [InlineData("https://pay.sepay.vn/v1/checkout/init", true)]
    [InlineData("https://pay-sandbox.sepay.vn/v1/checkout/init", true)]
    [InlineData("http://pay.sepay.vn/v1/checkout/init", false)]
    [InlineData("https://pay.sepay.vn.evil.example/v1/checkout/init", false)]
    public void Only_the_checkout_pages_the_frontend_posts_to_count_as_configured(string checkoutUrl, bool configured)
    {
        var options = new SePayOptions
        {
            MerchantId = "m", MerchantSecretKey = FakeMerchantSecret, IpNSecretKey = FakeIpnSecret,
            CheckoutUrl = checkoutUrl,
        };
        Assert.Equal(configured, options.IsConfigured);
    }
}
