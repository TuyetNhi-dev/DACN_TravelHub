using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Payments;

namespace TravelHub.Api.Features.Bookings;

/// <summary>
/// Payment flows (simulated and VNPAY) and tour hold expiry.
/// Every state change runs on the order row locked FOR UPDATE so the expiry job and a payment
/// can never both win, and seats are released exactly once.
/// </summary>
public sealed partial class BookingPaymentService(
    BookingRepository repository,
    BookingService bookings,
    VietnamClock clock,
    ILogger<BookingPaymentService> logger,
    VnPayPaymentGateway vnPayGateway,
    SePayPaymentGateway sePayGateway,
    SePayOrderClient sePayOrders,
    BookingEmailNotifier emails,
    IOptions<BookingOptions> options)
{
    public const string HoldExpiredCode = "hold_expired";
    public const string PaymentOverdueCode = "payment_overdue";
    private const string OverdueReason = "Quá hạn thanh toán sau khi đối tác xác nhận";
    public const string SimulatedPaymentDisabledCode = "simulated_payment_disabled";

    /// <summary>Refuses simulated payment unless the server turned it on, so a customer cannot confirm for free.</summary>
    public static void EnsureSimulatedPaymentEnabled(BookingOptions settings)
    {
        if (!settings.SimulatedPaymentEnabled)
            throw ApiException.Forbidden("Thanh toán mô phỏng đã tắt. Vui lòng chọn VNPAY hoặc SePay.",
                SimulatedPaymentDisabledCode);
    }

    public async Task<BookingDetailDto> PayAsync(ulong customerId, string rawId, PayBookingRequest request,
        CancellationToken ct)
    {
        EnsureSimulatedPaymentEnabled(options.Value);
        var bookingId = ResourceId.Parse(rawId, "id");
        var key = IdempotencyKey(request.IdempotencyKey);
        var now = clock.UtcNow;
        await using (var session = await repository.BeginWriteAsync(ct))
        {
            var item = await session.LockItemAsync(bookingId, ct);
            if (item is null || item.CustomerId != customerId)
                throw ApiException.NotFound("Không tìm thấy đơn đặt chỗ.");
            // A retried request with the same key returns the already-paid order instead of paying twice.
            if (await session.HasPaymentAsync(bookingId, key, ct))
                return await bookings.GetForCustomerAsync(customerId, rawId, ct);
            if (BookingLifecycle.IsHoldExpired(item.HoldsSeats, item.Status, item.HoldExpiresAt, now))
            {
                await ReleaseExpiredAsync(session, item, ct);
                throw new ApiException(StatusCodes.Status409Conflict,
                    "Đã hết thời gian giữ chỗ nên đơn đã bị hủy. Vui lòng đặt lại.", HoldExpiredCode);
            }
            if (BookingLifecycle.IsPaymentOverdue(item.HoldsSeats, item.Status, item.PaymentDueAt, now))
            {
                await CancelOverdueAsync(session, item, ct);
                throw new ApiException(StatusCodes.Status409Conflict,
                    "Đã quá hạn thanh toán nên đơn đã bị hủy. Vui lòng đặt lại.", PaymentOverdueCode);
            }
            var balance = DepositRules.CanPayBalance(item.Status, item.BalanceDue, item.BalanceDueAt, now);
            if (!balance
                && !BookingLifecycle.CanPay(item.HoldsSeats, item.Status, item.HoldExpiresAt, now, item.PaymentDueAt))
                throw ApiException.Conflict(item.HoldsSeats
                    ? "Đơn không còn ở trạng thái chờ thanh toán."
                    : "Đơn chưa được đối tác xác nhận hoặc đã được thanh toán.");
            var (amount, purpose) = DepositRules.AmountDue(item)!.Value;
            if (!await session.TryInsertPaymentAsync(bookingId, amount, key, now, ct, purpose))
                throw ApiException.Conflict("Mã thanh toán đã được dùng cho một đơn khác.");
            await RecordPaidAsync(session, item, purpose, ct);
            await session.CommitAsync(ct);
        }
        logger.LogInformation("Booking {BookingId} paid (simulated)", bookingId);
        await emails.SendPaymentReceivedAsync(bookingId, ct);
        return await bookings.GetForCustomerAsync(customerId, rawId, ct);
    }

    /// <summary>Cancels every seat hold (tour or flight deal) that expired unpaid; returns how many.</summary>
    public async Task<int> ExpireHoldsAsync(CancellationToken ct)
    {
        var cancelled = 0;
        foreach (var bookingId in await repository.ListExpiredHoldsAsync(clock.UtcNow, ct))
        {
            await using var session = await repository.BeginWriteAsync(ct);
            var item = await session.LockItemAsync(bookingId, ct);
            // Re-checked under the lock: the customer may have paid since the list was read.
            if (item is null || !BookingLifecycle.IsHoldExpired(item.HoldsSeats, item.Status, item.HoldExpiresAt,
                    clock.UtcNow)) continue;
            await ReleaseExpiredAsync(session, item, ct);
            cancelled++;
        }
        return cancelled + await ExpireOverduePaymentsAsync(ct) + await ExpireOverdueBalancesAsync(ct);
    }

    /// <summary>
    /// Partner orders past their payment window (bookings.payment_due_at): cancelled once each, re-checked under the
    /// row lock and compare-and-set like the seat holds, so a payment that won the race is never undone.
    /// </summary>
    private async Task<int> ExpireOverduePaymentsAsync(CancellationToken ct)
    {
        var cancelled = 0;
        foreach (var bookingId in await repository.ListOverduePaymentsAsync(clock.UtcNow, ct))
        {
            await using var session = await repository.BeginWriteAsync(ct);
            var item = await session.LockItemAsync(bookingId, ct);
            if (item is null
                || !BookingLifecycle.IsPaymentOverdue(item.HoldsSeats, item.Status, item.PaymentDueAt, clock.UtcNow))
                continue;
            await CancelOverdueAsync(session, item, ct);
            cancelled++;
        }
        return cancelled;
    }

    // -------------------------------------------------------------------------
    // VNPAY flows
    // -------------------------------------------------------------------------

    /// <summary>
    /// Phase 1 — generates a VNPAY payment URL and returns a redirect response.
    /// No state is changed; the booking transitions to confirmed only after the IPN or verify-return.
    /// </summary>
    public async Task<PayBookingResponse> InitiateVnPayAsync(ulong customerId, string rawId,
        string clientIpAddress, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var detail = await bookings.GetForCustomerAsync(customerId, rawId, ct);
        if (!detail.CanPay && !detail.CanPayBalance)
            throw ApiException.Conflict(detail.HoldExpiresAt <= now
                ? "Đã hết thời gian giữ chỗ. Vui lòng đặt lại."
                : "Đơn không ở trạng thái chờ thanh toán.");

        var bookingId = ResourceId.Parse(rawId, "id");
        // A new transaction for exactly what is due now: the deposit, the total, or the balance.
        var orderInfo = detail.CanPayBalance ? $"Thanh toan phan con lai tour {detail.Code}"
            : detail.Payment?.Plan == PaymentPlan.Deposit ? $"Thanh toan coc tour {detail.Code}"
            : $"Thanh toan tour {detail.Code}";
        var deadline = detail.CanPayBalance ? BalanceDeadline(detail.Payment!.BalanceDueAt!.Value, now)
            : VnPayDeadline(detail.HoldExpiresAt);
        var urlRequest = new CreatePaymentUrlRequest(
            detail.Code, (long)detail.AmountDueNow!.Value, orderInfo, now, deadline, clientIpAddress);

        var result = vnPayGateway.CreatePaymentUrl(urlRequest);
        logger.LogInformation("VNPAY payment URL created for booking {BookingId}", bookingId);
        return PayBookingResponse.Redirect(result.RedirectUrl!);
    }

    /// <summary>
    /// VNPAY needs an expiry, which only seat holds (tours, flight deals) have; partner quotes (hotels, ordinary
    /// flights) are paid another way, so they get a 409 instead of a crash.
    /// </summary>
    public static DateTime VnPayDeadline(DateTime? holdExpiresAt) => holdExpiresAt
        ?? throw ApiException.Conflict("Đơn này chưa thanh toán qua VNPAY được.");

    public async Task<PayBookingResponse> InitiateSePayAsync(ulong customerId, string rawId,
        CancellationToken ct)
    {
        var detail = await bookings.GetForCustomerAsync(customerId, rawId, ct);
        if (!detail.CanPay)
            throw ApiException.Conflict("Đơn không ở trạng thái chờ thanh toán hoặc đã hết hạn giữ chỗ.");
        var fields = sePayGateway.CreateCheckoutFields(detail.Code, (long)detail.Total,
            $"Thanh toan don {detail.Code}", detail.Id);
        return PayBookingResponse.FormPost(sePayGateway.CheckoutUrl, fields);
    }

    public async Task<bool> HandleSePayIpnAsync(SePayIpnRequest request, CancellationToken ct)
    {
        // Other notices (voids, unpaid states) are acknowledged so SePay stops resending them.
        if (!request.IsPaidInVnd) return true;
        var outcome = await RecordSePayAsync(request.Payment, SePayIpnRequest.Source, ct);
        // A refund queued is still a delivered notice: acknowledged so SePay stops resending it.
        return outcome is VnPayConfirmOutcome.Confirm or VnPayConfirmOutcome.AlreadyProcessed
            or VnPayConfirmOutcome.RefundNeeded or VnPayConfirmOutcome.DuplicatePayment;
    }

    /// <summary>
    /// The customer is back from SePay: the server asks SePay's order-detail API itself and records what it says,
    /// exactly as the IPN would. Without a paid transaction (yet) the order is returned unchanged.
    /// </summary>
    public async Task<BookingDetailDto> VerifySePayAsync(ulong customerId, string rawId, CancellationToken ct)
    {
        var detail = await bookings.GetForCustomerAsync(customerId, rawId, ct);
        var payment = await sePayOrders.FindPaidAsync(detail.Code, ct);
        if (payment is null) return detail;
        await RecordSePayAsync(payment, SePayOrderDetailSource, ct);
        return await bookings.GetForCustomerAsync(customerId, rawId, ct);
    }

    private const string SePayOrderDetailSource = "order_detail";

    /// <summary>Shared by the IPN and the order-detail check; idempotent per SePay transaction.</summary>
    private async Task<VnPayConfirmOutcome> RecordSePayAsync(SePayPayment payment, string source,
        CancellationToken ct)
    {
        var bookingId = await repository.FindIdByCodeAsync(payment.InvoiceNumber, ct);
        if (bookingId is null) return VnPayConfirmOutcome.BookingNotFound;
        await using var session = await repository.BeginWriteAsync(ct);
        var item = await session.LockItemAsync(bookingId.Value, ct);
        if (item is null) return VnPayConfirmOutcome.BookingNotFound;
        var key = payment.IdempotencyKey;
        var existing = await session.FindPaymentStatusByKeyAsync(key, ct);
        var outcome = VnPayConfirmDecision.Evaluate(item, payment.Amount, existing is not null);
        if (outcome == VnPayConfirmOutcome.Confirm)
        {
            await session.TryInsertGatewayPaymentAsync(bookingId.Value, item.Total, key, payment.TransactionId,
                PaymentStatus.Succeeded, payment.Metadata(source), clock.UtcNow, ct, PaymentProvider.SePay);
            await BookingLifecycle.TransitionAsync(session, item, BookingItemStatus.Confirmed, null, ct);
            await session.CommitAsync(ct);
            await emails.SendPaymentReceivedAsync(bookingId.Value, ct);
            logger.LogInformation("SePay booking {BookingId} confirmed ({Source})", bookingId, source);
            return outcome;
        }
        // Money the order cannot take (cancelled by the expiry job, or paid already): queue a full refund, once per
        // transaction.
        var refund = outcome is VnPayConfirmOutcome.RefundNeeded or VnPayConfirmOutcome.DuplicatePayment;
        if (refund && await session.TryInsertGatewayPaymentAsync(bookingId.Value, payment.Amount, key,
                payment.TransactionId, PaymentStatus.RefundNeeded, payment.Metadata(source), clock.UtcNow, ct,
                PaymentProvider.SePay))
            await session.InsertLateRefundAsync(item.ItemId, key, RefundReason(outcome), ct);
        await session.CommitAsync(ct);
        if (!refund && outcome != VnPayConfirmOutcome.AlreadyProcessed)
            logger.LogWarning("SePay payment for booking {BookingId} rejected with outcome {Outcome} ({Source})",
                bookingId, outcome, source);
        return outcome;
    }

    /// <summary>
    /// Entry point for both the IPN and the verify-return endpoint. Only signed callbacks touch the database;
    /// both paths are idempotent per TxnRef, so whichever arrives first wins and the other replays it.
    /// </summary>
    public async Task<VnPayConfirmResult> HandleVnPayCallbackAsync(
        IReadOnlyDictionary<string, string> callback, CancellationToken ct)
    {
        var verified = vnPayGateway.VerifyCallback(callback);
        if (!verified.SignatureValid)
        {
            logger.LogWarning("VNPAY callback rejected: {Reason}", verified.FailureReason);
            return new VnPayConfirmResult(VnPayConfirmOutcome.InvalidSignature, null);
        }
        // Kept in payments.gateway_meta for reconciliation; it never contains the HashSecret.
        var raw = new Dictionary<string, string>(callback);
        if (verified.IsSuccess)
            return await ConfirmVnPayAsync(verified.TxnRef, verified.TransactionNo, verified.AmountVnd,
                verified.ResponseCode, raw, ct);
        return await RecordVnPayFailureAsync(verified, raw, ct);
    }

    /// <summary>The booking stays payable until its hold expires; only the attempt is recorded.</summary>
    private async Task<VnPayConfirmResult> RecordVnPayFailureAsync(
        GatewayVerifyResult verified, IDictionary<string, string> raw, CancellationToken ct)
    {
        var bookingId = await repository.FindIdByCodeAsync(
            VnPayPaymentGateway.BookingCodeFromTxnRef(verified.TxnRef), ct);
        if (bookingId is null) return new VnPayConfirmResult(VnPayConfirmOutcome.BookingNotFound, null);

        await using (var session = await repository.BeginWriteAsync(ct))
        {
            // A duplicate callback hits the unique key and inserts nothing.
            await session.TryInsertGatewayPaymentAsync(bookingId.Value, verified.AmountVnd, verified.TxnRef,
                verified.TransactionNo, PaymentStatus.Failed, raw, clock.UtcNow, ct);
            await session.CommitAsync(ct);
        }
        logger.LogInformation("VNPAY payment failed for booking {BookingId}, TxnRef {TxnRef}, code {Code}",
            bookingId, verified.TxnRef, verified.ResponseCode);
        return new VnPayConfirmResult(VnPayConfirmOutcome.PaymentFailed, null, bookingId.Value.ToString(),
            verified.FailureReason);
    }

    /// <summary>
    /// Phase 2 — called from the IPN handler or verify-return endpoint after VNPAY confirms payment.
    /// Idempotent: calling twice with the same TxnRef returns the same outcome.
    /// </summary>
    public async Task<VnPayConfirmResult> ConfirmVnPayAsync(
        string txnRef, string transactionNo, long amountVnd,
        string responseCode, IDictionary<string, string> rawCallback, CancellationToken ct)
    {
        var bookingCode = VnPayPaymentGateway.BookingCodeFromTxnRef(txnRef);
        var bookingId = await repository.FindIdByCodeAsync(bookingCode, ct);
        if (bookingId is null)
        {
            logger.LogWarning("VNPAY IPN for unknown booking code {Code}", bookingCode);
            return new VnPayConfirmResult(VnPayConfirmOutcome.BookingNotFound, null);
        }

        await using var session = await repository.BeginWriteAsync(ct);
        var item = await session.LockItemAsync(bookingId.Value, ct);
        if (item is null)
            return new VnPayConfirmResult(VnPayConfirmOutcome.BookingNotFound, null);

        var existingStatus = await session.FindPaymentStatusByKeyAsync(txnRef, ct);
        var outcome = VnPayConfirmDecision.Evaluate(item, amountVnd, existingStatus is not null);

        switch (outcome)
        {
            case VnPayConfirmOutcome.AlreadyProcessed:
                await session.CommitAsync(ct);
                // A replay (IPN retry, or return page after IPN) reports what the first callback recorded.
                var replayed = existingStatus switch
                {
                    PaymentStatus.Succeeded => VnPayConfirmOutcome.AlreadyProcessed,
                    PaymentStatus.RefundNeeded => RefundOutcome(item),
                    _ => VnPayConfirmOutcome.PaymentFailed,
                };
                return new VnPayConfirmResult(replayed, await LoadBookingDetailAsync(bookingId.Value, ct),
                    bookingId.Value.ToString());

            case VnPayConfirmOutcome.Confirm or VnPayConfirmOutcome.ConfirmBalance:
                var (due, purpose) = DepositRules.AmountDue(item)!.Value;
                await session.TryInsertGatewayPaymentAsync(bookingId.Value, due, txnRef,
                    transactionNo, PaymentStatus.Succeeded, rawCallback, clock.UtcNow, ct, purpose: purpose);
                await RecordPaidAsync(session, item, purpose, ct);
                await session.CommitAsync(ct);
                logger.LogInformation("VNPAY booking {BookingId} confirmed, TxnRef {TxnRef}", bookingId, txnRef);
                await emails.SendPaymentReceivedAsync(bookingId.Value, ct);
                return new VnPayConfirmResult(outcome, await LoadBookingDetailAsync(bookingId.Value, ct),
                    bookingId.Value.ToString());

            case VnPayConfirmOutcome.RefundNeeded or VnPayConfirmOutcome.DuplicatePayment:
                // VNPAY charged the customer but the booking cannot take the money (cancelled by the job, or paid
                // already through another tab). Queue it for a manual refund, once.
                if (await session.TryInsertGatewayPaymentAsync(bookingId.Value, item.Total, txnRef,
                        transactionNo, PaymentStatus.RefundNeeded, rawCallback, clock.UtcNow, ct))
                    await session.InsertLateRefundAsync(item.ItemId, txnRef, RefundReason(outcome), ct);
                await session.CommitAsync(ct);
                logger.LogWarning("VNPAY collected money for booking {BookingId} that cannot take it ({Outcome}), "
                    + "TxnRef {TxnRef}. Manual refund required.", bookingId, outcome, txnRef);
                return new VnPayConfirmResult(outcome, null, bookingId.Value.ToString());

            case VnPayConfirmOutcome.AmountMismatch:
                await session.TryInsertGatewayPaymentAsync(bookingId.Value, amountVnd, txnRef,
                    transactionNo, PaymentStatus.Failed, rawCallback, clock.UtcNow, ct);
                await session.CommitAsync(ct);
                logger.LogError(
                    "VNPAY amount mismatch for booking {BookingId}: expected {Expected} VND, received {Actual} VND, TxnRef {TxnRef}",
                    bookingId, item.Total, amountVnd, txnRef);
                return new VnPayConfirmResult(outcome, null, bookingId.Value.ToString());

            default:
                logger.LogWarning("VNPAY callback for booking {BookingId} in unexpected status {Status}",
                    bookingId, item.Status);
                return new VnPayConfirmResult(outcome, null, bookingId.Value.ToString());
        }
    }

    private static string RefundReason(VnPayConfirmOutcome outcome) =>
        outcome == VnPayConfirmOutcome.DuplicatePayment ? RefundReasons.DuplicatePayment : RefundReasons.LatePayment;

    /// <summary>A replayed refund_needed payment: a duplicate if the order is paid, else a late payment.</summary>
    private static VnPayConfirmOutcome RefundOutcome(LockedItem item) =>
        item.Status is BookingItemStatus.Confirmed or BookingItemStatus.Completed
            ? VnPayConfirmOutcome.DuplicatePayment
            : VnPayConfirmOutcome.RefundNeeded;

    private async Task<BookingDetailDto?> LoadBookingDetailAsync(ulong bookingId, CancellationToken ct)
    {
        var row = await repository.FindDetailAsync(bookingId, ct);
        if (row is null) return null;
        var summary = row.Summary;
        var holdsSeats = BookingLifecycle.HoldsSeats(summary.ServiceType, summary.HoldExpiresAt);
        var canPay = BookingLifecycle.CanPay(holdsSeats, summary.ItemStatus, summary.HoldExpiresAt, clock.UtcNow,
            summary.PaymentDueAt);
        return BookingMapper.ToDetail(row, canCancel: false, canPay, includeCustomer: false, serverNow: clock.UtcNow);
    }

    // -------------------------------------------------------------------------

    /// <summary>Cancels an unpaid partner order whose payment window closed, then tells the customer why.</summary>
    private async Task CancelOverdueAsync(BookingWriteSession session, LockedItem item, CancellationToken ct)
    {
        await BookingLifecycle.CloseAsync(session, item, BookingItemStatus.Cancelled, ct);
        await session.CommitAsync(ct);
        logger.LogInformation("Partner order {BookingId} cancelled: payment deadline passed", item.BookingId);
        await emails.SendCancelledAsync(item.BookingId, null, OverdueReason, ct);
    }

    private async Task ReleaseExpiredAsync(BookingWriteSession session, LockedItem item, CancellationToken ct)
    {
        await BookingLifecycle.CloseAsync(session, item, BookingItemStatus.Cancelled, ct);
        await session.CommitAsync(ct);
        logger.LogInformation("Tour hold for booking {BookingId} expired; {Seats} seats released",
            item.BookingId, item.Seats);
    }

    /// <summary>Client-supplied key (letters, digits, dash) or a fresh one when the client sends none.</summary>
    private static string IdempotencyKey(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return Guid.NewGuid().ToString("N");
        var key = raw.Trim();
        if (key.Length > BookingLimits.MaxIdempotencyKeyLength || !KeyPattern().IsMatch(key))
            throw new ApiValidationException(new Dictionary<string, string[]>
            {
                ["idempotencyKey"] = ["Mã thanh toán không hợp lệ."],
            });
        return key;
    }

    [GeneratedRegex("^[A-Za-z0-9-]+$")]
    private static partial Regex KeyPattern();
}
