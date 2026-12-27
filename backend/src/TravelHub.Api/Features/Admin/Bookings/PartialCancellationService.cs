using System.Globalization;
using Microsoft.Extensions.Options;
using MySqlConnector;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Admin.Bookings;

/// <param name="ExpectedPolicyRefund">The fee-table refund the screen showed; a different one now means 409.</param>
/// <param name="RefundAmount">What staff refund: at least the fee-table refund, at most what the part cost.</param>
public sealed record PartialCancelRequest(IReadOnlyList<string>? PassengerIds, decimal? RefundAmount,
    decimal? ExpectedPolicyRefund, string? Reason);

/// <param name="BalanceAfter">Still owed after the change (deposit orders); 0 when paid in full.</param>
public sealed record PartialCancelQuoteDto(int Seats, decimal CancelledAmount, int DaysBeforeDeparture,
    int FeePercent, decimal Fee, decimal PolicyRefund, decimal BalanceAfter = 0);

/// <summary>
/// "Hủy bớt khách" (plan-biz-6, 6b): branch managers and admins of the selling branch remove travellers from a paid
/// tour order before departure. One transaction: travellers, counts and price lines, seats, refund, ticket version,
/// booking_changes and the audit row; the customer is emailed after the commit.
/// </summary>
public sealed class PartialCancellationService(AdminAccessService accessService, BookingRepository repository,
    AdminBookingService bookings, VietnamClock clock, IOptions<BookingOptions> options, BookingEmailNotifier emails,
    ILogger<PartialCancellationService> logger)
{
    private const string NotFound = "Không tìm thấy đơn đặt chỗ.";
    private const int Deadlock = 1213;
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

    /// <param name="Settled">The shared formula: the customer owes the new total plus the fee; paid in full this
    /// refunds the cancelled value less the fee, as before.</param>
    private sealed record Prepared(LockedItem Item, IReadOnlyList<OrderPassengerRow> Passengers,
        PartialCancelPlan Plan, CancellationQuoteDto Quote, SettlementDto Settled);

    /// <summary>Read-only: the transaction is never committed, so nothing is changed or kept locked.</summary>
    public async Task<PartialCancelQuoteDto> QuoteAsync(Account account, string rawId, string? passengerIds,
        CancellationToken ct)
    {
        var access = await accessService.RequireManagerAsync(account, ct);
        var ids = Ids(passengerIds?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        await using var session = await repository.BeginWriteAsync(ct);
        var prepared = await PrepareAsync(session, access, ResourceId.Parse(rawId, "id"), ids, ct);
        var (plan, quote, settled) = (prepared.Plan, prepared.Quote, prepared.Settled);
        return new PartialCancelQuoteDto(plan.Seats, plan.CancelledAmount, quote.DaysBeforeDeparture,
            quote.FeePercent, quote.Fee, settled.Refund, settled.Balance);
    }

    public async Task<BookingDetailDto> CancelAsync(Account account, string rawId, PartialCancelRequest request,
        CancellationToken ct)
    {
        var access = await accessService.RequireManagerAsync(account, ct);
        var ids = Ids(request.PassengerIds);
        var reason = StaffReasonRules.Valid(request.Reason);
        var bookingId = ResourceId.Parse(rawId, "id");
        (IReadOnlyList<string> Names, decimal Refund) done;
        try
        {
            done = await RunAsync(access, bookingId, ids, request, reason, ct);
        }
        catch (MySqlException error) when (error.Number == Deadlock)
        {
            throw ApiException.Conflict("Đơn hoặc lịch đang được cập nhật, vui lòng thử lại.");
        }
        logger.LogInformation("Booking {BookingId}: {Count} travellers cancelled by operator {OperatorId}",
            bookingId, done.Names.Count, account.User.Id);
        await emails.SendPassengersCancelledAsync(bookingId, done.Names, done.Refund, ct);
        return await bookings.GetAsync(account, rawId, ct);
    }

    private async Task<(IReadOnlyList<string> Names, decimal Refund)> RunAsync(AdminAccess access, ulong bookingId,
        IReadOnlyList<ulong> ids, PartialCancelRequest request, string reason, CancellationToken ct)
    {
        await using var session = await repository.BeginWriteAsync(ct);
        var (item, passengers, plan, quote, settled) = await PrepareAsync(session, access, bookingId, ids, ct);
        if (request.ExpectedPolicyRefund != settled.Refund)
            throw ApiException.Conflict("Mức phí đã thay đổi, vui lòng xem lại báo giá trước khi hủy.");
        var refund = request.RefundAmount ?? throw Field("refundAmount", "Nhập số tiền hoàn (0 nếu không hoàn).");
        var owing = item.BalanceDue > 0;
        // An order still owing settles by the formula only: waiving a fee there would lower the debt, not refund.
        if (owing && refund != settled.Refund)
            throw Field("refundAmount", "Đơn còn nợ: số hoàn theo công thức, không chỉnh tay ở đây.");
        PaidCancellationRules.CheckAmount(refund, plan.CancelledAmount, settled.Refund);
        var names = passengers.Where(p => ids.Contains(p.Id)).Select(p => p.FullName).ToList();
        if (!await session.CancelPassengersAsync(item.ItemId, ids, access.UserId, ct)
            || !await session.ShrinkTourItemAsync(item.ItemId, plan.Adults, plan.Children, plan.Infants,
                item.Snapshot! with { PriceLines = plan.RemainingLines }, ct))
            throw ApiException.Conflict("Đơn vừa được người khác cập nhật, hãy tải lại.");
        if (plan.Seats > 0) await session.ReleaseSeatsAsync(item.DepartureId!.Value, plan.Seats, ct);
        var refundId = await QueueRefundAsync(session, item, refund, quote.RefundAmount, access.UserId, ct);
        await session.BumpTicketVersionAsync(item.ItemId, ct);
        var fee = owing ? quote.Fee : plan.CancelledAmount - refund;
        await session.SetOrderValueAsync(bookingId, item.SettlementValue - plan.CancelledAmount, ct);
        if (owing && !await session.SetBalanceAsync(bookingId, item.BalanceDue, settled.Balance, null, ct))
            throw ApiException.Conflict("Đơn vừa được người khác cập nhật, hãy tải lại.");
        var summary = Summary(names, refund, fee) + (owing ? $" Còn nợ {Money(settled.Balance)}." : "");
        await session.InsertBookingChangeAsync(new NewBookingChange(bookingId, BookingChangeType.PartialCancel,
            -plan.Seats, -refund, fee, refundId, summary, reason, access.UserId), ct);
        await session.WriteAuditAsync(await accessService.AuditAsync(access, AuditActions.BookingCancel,
            AuditEntities.Booking, ResourceId.Format(bookingId), item.SellingBranchId,
            $"{summary} Đơn #{bookingId}. Lý do: {reason}",
            [new AuditChange("passengers", Count(passengers.Count), Count(passengers.Count - names.Count))], ct), ct);
        await session.CommitAsync(ct);
        return (names, refund);
    }

    private async Task<Prepared> PrepareAsync(BookingWriteSession session, AdminAccess access, ulong bookingId,
        IReadOnlyList<ulong> ids, CancellationToken ct)
    {
        // Lock order shared with date change and departure cancellation: the departure first, then the order.
        var departureId = await session.FindTourDepartureAsync(bookingId, ct);
        if (departureId is { } id) await session.LockDeparturesAsync(id, id, ct);
        var item = await session.LockItemAsync(bookingId, ct) ?? throw ApiException.NotFound(NotFound);
        AdminAccessService.EnsureCanManage(access, item.SellingBranchId, NotFound);
        if (item.ServiceType != ServiceType.Tour || item.Snapshot is null)
            throw ApiException.Conflict("Chỉ hủy bớt khách được với đơn tour.");
        if (item.DepartureId != departureId) throw ApiException.Conflict("Đơn vừa được đổi lịch, hãy tải lại.");
        var today = clock.Today;
        if (PaidCancellationRules.Refusal(item.Status, item.StartDate, today) is { } refusal)
            throw ApiException.Conflict(refusal);
        var passengers = await session.LockActivePassengersAsync(item.ItemId, ct);
        var plan = PartialCancelRules.Plan(
            passengers.Select(p => new PartialCancelPassenger(p.Id, p.Type, p.CheckedIn)).ToList(), ids,
            item.Snapshot.PriceLines, item.Subtotal, item.Discount);
        var quote = CancellationPolicy.Quote(plan.CancelledAmount, item.StartDate!.Value, today, item.NonRefundable,
            options.Value.EffectiveCancellationTiers);
        var settled = CancellationPolicy.Settle(quote.Fee, item.SettlementValue - plan.CancelledAmount,
            CancellationPolicy.PaidTowardOrder(item.SettlementValue, item.BalanceDue));
        return new Prepared(item, passengers, plan, quote, settled);
    }

    /// <summary>The payment row is locked while its refunds are summed, so they never pass what it collected.</summary>
    private static async Task<ulong?> QueueRefundAsync(BookingWriteSession session, LockedItem item, decimal refund,
        decimal policy, ulong actorId, CancellationToken ct)
    {
        if (refund <= 0) return null;
        var (paid, owed) = await session.LockPaymentRoomAsync(item.BookingId, ct);
        RefundApprovalRules.EnsureWithinPayment(paid, owed, refund);
        await session.InsertRefundAsync(item.BookingId, item.ItemId, refund, "Hủy bớt khách khỏi đơn", policy, actorId,
            ct);
        return await session.LastInsertIdAsync(ct);
    }

    private static string Summary(IReadOnlyList<string> names, decimal refund, decimal fee) =>
        $"Hủy {names.Count} khách ({string.Join(", ", names)}), hoàn {Money(refund)}, phí {Money(fee)}.";

    private static string Money(decimal amount) => amount.ToString("N0", Vietnamese) + " ₫";

    private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static IReadOnlyList<ulong> Ids(IEnumerable<string>? raw)
    {
        var list = raw?.ToList() ?? [];
        if (list.Count == 0 || list.Any(id => !ResourceId.TryParse(id, out _)))
            throw Field("passengerIds", "Chọn khách cần hủy.");
        return list.Select(id => ResourceId.Parse(id, "passengerIds")).Distinct().ToList();
    }

    private static ApiValidationException Field(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });
}
