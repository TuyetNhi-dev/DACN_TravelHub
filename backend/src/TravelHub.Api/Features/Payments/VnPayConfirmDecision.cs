using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Payments;

public enum VnPayConfirmOutcome
{
    /// <summary>Booking is pending (seats held); proceed to confirm.</summary>
    Confirm,
    /// <summary>A confirmed deposit order paying its balance: record it, nothing is owed after.</summary>
    ConfirmBalance,
    /// <summary>A payment row already exists for this TxnRef — idempotent, return existing state.</summary>
    AlreadyProcessed,
    /// <summary>VNPAY amount ÷ 100 does not match booking.total — reject and log.</summary>
    AmountMismatch,
    /// <summary>
    /// Booking was cancelled by the expiry job before the IPN arrived. Seats already released.
    /// VNPAY collected money; a manual refund is required.
    /// </summary>
    RefundNeeded,
    /// <summary>
    /// The booking was already paid by another transaction (two payment tabs, both paid). The gateway still took
    /// this money: it is recorded and queued for a full refund.
    /// </summary>
    DuplicatePayment,
    /// <summary>Booking is in an unexpected status (rejected, failed, etc.).</summary>
    BookingNotPayable,
    /// <summary>TxnRef points to no booking.</summary>
    BookingNotFound,
    /// <summary>Signature missing or wrong; the callback was ignored.</summary>
    InvalidSignature,
    /// <summary>Signed callback reporting an unsuccessful payment (cancelled, declined…); booking unchanged.</summary>
    PaymentFailed,
}

/// <param name="BookingId">Set whenever the booking was identified, so the result page can link back to it.</param>
/// <param name="FailureReason">VNPAY's reason when the payment itself failed.</param>
public sealed record VnPayConfirmResult(
    VnPayConfirmOutcome Outcome, BookingDetailDto? Booking, string? BookingId = null, string? FailureReason = null);

/// <summary>
/// Pure, side-effect-free decision logic for processing a VNPAY IPN or verify-return callback.
/// All database I/O happens in BookingPaymentService; this class is independently unit-testable.
/// </summary>
public static class VnPayConfirmDecision
{
    /// <param name="item">Booking item locked FOR UPDATE before calling this method.</param>
    /// <param name="amountVnd">vnp_Amount ÷ 100 from the VNPAY callback.</param>
    /// <param name="alreadyProcessed">True when any payment row for this TxnRef already exists.</param>
    public static VnPayConfirmOutcome Evaluate(LockedItem item, long amountVnd, bool alreadyProcessed)
    {
        if (alreadyProcessed) return VnPayConfirmOutcome.AlreadyProcessed;

        // The amount is checked against what the server says is due (deposit, total or balance), never the client's.
        if (DepositRules.AmountDue(item) is { } due)
        {
            if (amountVnd != (long)due.Amount) return VnPayConfirmOutcome.AmountMismatch;
            if (due.Purpose == PaymentPurpose.Balance) return VnPayConfirmOutcome.ConfirmBalance;
        }
        else if (!DepositRules.ChargeableAmounts(item).Contains(amountVnd)) return VnPayConfirmOutcome.AmountMismatch;

        return item.Status switch
        {
            // E1: status is still "pending" even if hold_expires_at has passed. The FOR UPDATE lock
            // means the expiry job has not yet run — seats are still held. Confirm the booking.
            BookingItemStatus.Pending        => VnPayConfirmOutcome.Confirm,
            BookingItemStatus.AwaitingPayment => VnPayConfirmOutcome.Confirm,

            // Expiry job cancelled the booking and released seats before the IPN arrived.
            BookingItemStatus.Cancelled      => VnPayConfirmOutcome.RefundNeeded,

            // Paid already through another transaction: this second charge must be refunded, not ignored.
            BookingItemStatus.Confirmed or BookingItemStatus.Completed => VnPayConfirmOutcome.DuplicatePayment,

            // Any other status (rejected, failed) is unexpected at this point.
            _                                => VnPayConfirmOutcome.BookingNotPayable,
        };
    }
}
