using System.Globalization;

namespace TravelHub.Api.Features.Payments;

/// <summary>
/// One SePay payment, as the IPN or the order-detail API reports it. Both are judged by this one rule and keyed by
/// the order's invoice number (our booking code): SePay requires it unique and an order is captured once, while its
/// docs never say whether the IPN's transaction id equals the order-detail API's. So whichever path arrives first
/// records the payment and the other replays it (docs/setup/sepay.md, "Chống ghi trùng").
/// </summary>
public sealed record SePayPayment(SePayOrder Order, SePayTransaction Transaction)
{
    public const string KeyPrefix = "sepay-";
    private const string Captured = "CAPTURED";
    private const string Approved = "APPROVED";
    private const string Payment = "PAYMENT";
    private const string Vnd = "VND";

    public string InvoiceNumber => Order.InvoiceNumber;
    /// <summary>Kept for staff reconciliation only; never part of the key.</summary>
    public string TransactionId => Transaction.TransactionId ?? Transaction.Id ?? "";
    public string IdempotencyKey => KeyPrefix + InvoiceNumber;
    public long Amount => ParseVnd(Transaction.Amount);

    /// <summary>
    /// A captured, approved payment in VND whose order and transaction amounts agree. Amounts that do not parse
    /// as whole VND read as 0, so they must not count as agreeing.
    /// </summary>
    public bool IsPaidInVnd => !string.IsNullOrWhiteSpace(InvoiceNumber) && Order.OrderStatus == Captured
        && Transaction.TransactionStatus == Approved && Transaction.TransactionType == Payment
        && Order.Currency == Vnd && Transaction.Currency == Vnd && Amount > 0 && ParseVnd(Order.Amount) == Amount;

    /// <summary>Kept on the payment row for staff; never a secret.</summary>
    public Dictionary<string, string> Metadata(string source) => new()
    {
        ["source"] = source, ["orderStatus"] = Order.OrderStatus, ["transactionStatus"] = Transaction.TransactionStatus,
        ["invoiceNumber"] = InvoiceNumber, ["transactionId"] = Transaction.TransactionId ?? "",
        // What the customer chose on SePay's page (BANK_TRANSFER, NAPAS_BANK_TRANSFER or CARD).
        ["paymentMethod"] = Transaction.PaymentMethod ?? "",
    };

    private static long ParseVnd(string? raw) => decimal.TryParse(raw, NumberStyles.Number,
        CultureInfo.InvariantCulture, out var amount) && amount >= 0
        && amount <= long.MaxValue && decimal.Truncate(amount) == amount
        ? (long)amount
        : 0;
}
