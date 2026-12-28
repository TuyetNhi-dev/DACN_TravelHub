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
using TravelHub.Api.Features.RevenueManagement;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Admin.Bookings;

/// <param name="BalanceAfter">Still owed after the move (deposit orders); 0 when paid in full.</param>
public sealed record DateChangeOptionDto(string DepartureId, DateOnly DepartureDate, DateOnly ReturnDate,
    string DepartureFrom, int SeatsLeft, decimal NewPrice, int FeePercent, decimal Fee, decimal Refund, bool Allowed,
    string? Refusal, decimal BalanceAfter = 0);

/// <param name="ExpectedRefund">The fee-table refund the screen showed; a different one now means 409.</param>
/// <param name="RefundAmount">What staff refund: at least the fee-table refund (raise it to waive the fee).</param>
public sealed record DateChangeRequest(string? DepartureId, decimal? ExpectedRefund, decimal? RefundAmount,
    string? Reason);

/// <summary>
/// "Đổi ngày khởi hành" (plan-biz-6, 6c): branch managers and admins of the selling branch move a paid tour order to
/// another departure of the same tour costing the same or less. Departures are locked in id order before the order;
/// one transaction moves the seats, the item, its lines, the refund, the ticket version, booking_changes and audit.
/// When seats are sold by class, a departure is priced at the cheapest class open for the order's travellers.
/// </summary>
/// <param name="revenue">Null where a test builds the service by hand: departures then keep their single fare.</param>
public sealed class DateChangeService(AdminAccessService accessService, BookingRepository repository,
    AdminBookingService bookings, VietnamClock clock, IOptions<BookingOptions> options, BookingEmailNotifier emails,
    ILogger<DateChangeService> logger, IOptions<RevenueManagementOptions>? revenue = null)
{
    private const string NotFound = "Không tìm thấy đơn đặt chỗ.";
    private const int Deadlock = 1213;

    /// <summary>Read-only: every upcoming departure of the tour, with why a greyed-out one cannot be chosen.</summary>
    public async Task<IReadOnlyList<DateChangeOptionDto>> OptionsAsync(Account account, string rawId,
        CancellationToken ct)
    {
        var access = await accessService.RequireManagerAsync(account, ct);
        await using var session = await repository.BeginWriteAsync(ct);
        var item = await ManagedItemAsync(session, access, ResourceId.Parse(rawId, "id"), ct);
        var departureId = item.DepartureId!.Value;
        var today = clock.Today;
        var current = (await session.LockDeparturesAsync(departureId, departureId, ct)).Single();
        var feePercent = DateChangeRules.FeePercent(current.DepartureDate, today,
            options.Value.EffectiveDateChangeTiers);
        var party = await PartyAsync(session, item, ct);
        var paidLeft = await PaidLeftAsync(session, item.BookingId, ct);
        var candidates = (await session.ListTourDeparturesAsync(current.TourId, today, ct))
            .Where(d => d.Id != departureId).ToList();
        var classes = await ClassesAsync(session, candidates.Select(d => d.Id).ToList(), ct);
        return candidates.Select(d => Option(d, party, item, paidLeft, feePercent, today,
            FareFor(d, classes, party, today))).ToList();
    }

    public async Task<BookingDetailDto> ChangeAsync(Account account, string rawId, DateChangeRequest request,
        CancellationToken ct)
    {
        var access = await accessService.RequireManagerAsync(account, ct);
        var bookingId = ResourceId.Parse(rawId, "id");
        var targetId = ResourceId.Parse(request.DepartureId, "departureId");
        var reason = request.Reason is { } text && text.Trim().Length > 0 ? StaffReasonRules.Valid(text) : null;
        Moved moved;
        try
        {
            moved = await RunAsync(access, bookingId, targetId, request, reason, ct);
        }
        catch (MySqlException error) when (error.Number == Deadlock)
        {
            throw ApiException.Conflict("Lịch đang được cập nhật, vui lòng thử lại.");
        }
        logger.LogInformation("Booking {BookingId} moved to departure {DepartureId} by operator {OperatorId}",
            bookingId, targetId, account.User.Id);
        await emails.SendDateChangedAsync(bookingId, moved.Refund, moved.MeetingPoint, moved.MeetingTime, ct);
        return await bookings.GetAsync(account, rawId, ct);
    }

    private sealed record Moved(decimal Refund, string? MeetingPoint, TimeOnly? MeetingTime);

    private async Task<Moved> RunAsync(AdminAccess access, ulong bookingId, ulong targetId,
        DateChangeRequest request, string? reason, CancellationToken ct)
    {
        await using var session = await repository.BeginWriteAsync(ct);
        var fromId = await session.FindTourDepartureAsync(bookingId, ct) ?? throw ApiException.NotFound(NotFound);
        if (fromId == targetId) throw Field("departureId", "Chọn một ngày khởi hành khác ngày hiện tại.");
        var locked = await session.LockDeparturesAsync(fromId, targetId, ct);
        var from = locked.Single(d => d.Id == fromId);
        var to = locked.SingleOrDefault(d => d.Id == targetId)
            ?? throw ApiException.NotFound("Không tìm thấy lịch khởi hành.");
        var item = await ManagedItemAsync(session, access, bookingId, ct);
        if (item.DepartureId != fromId) throw ApiException.Conflict("Đơn vừa được đổi lịch, hãy tải lại.");
        if (to.TourId != from.TourId) throw Field("departureId", "Chỉ đổi sang lịch của cùng tour.");
        var party = await PartyAsync(session, item, ct);
        var fare = FareFor(to, await ClassesAsync(session, [to.Id], ct), party, clock.Today);
        var (choice, refund) = await DecideAsync(session, item, from, to, fare, request, ct);
        var counts = await session.GetTourCountsAsync(item.ItemId, ct);
        var seats = counts.Adults + counts.Children;
        if (!await session.TryReserveSeatsAsync(to.Id, seats, clock.Today, ct))
            throw ApiException.Conflict("Lịch mới vừa hết chỗ hoặc ngừng nhận khách, vui lòng chọn lịch khác.");
        await session.ReleaseSeatsAsync(from.Id, seats, ct);
        if (!await session.MoveTourItemAsync(item.ItemId, from.Id, to.Id, NewSnapshot(item, to, counts, fare), ct))
            throw ApiException.Conflict("Đơn vừa được người khác cập nhật, hãy tải lại.");
        if (fare is not null) await session.SetFareClassAsync(bookingId, fare.Code, ct);
        var refundId = await QueueRefundAsync(session, item, refund, choice.Refund, access.UserId, ct);
        await session.BumpTicketVersionAsync(item.ItemId, ct);
        await session.SetOrderValueAsync(bookingId, choice.NewPrice, ct);
        // A deposit order owes by the new date: the deadline (and its one reminder) follows the new departure.
        if (item.BalanceDue > 0 && !await session.SetBalanceAsync(bookingId, item.BalanceDue, choice.BalanceAfter,
                DepositRules.DueAtUtc(to.DepartureDate, options.Value.Deposit), ct))
            throw ApiException.Conflict("Đơn vừa được người khác cập nhật, hãy tải lại.");
        var summary = $"Đổi ngày khởi hành từ {Day(from.DepartureDate)} sang {Day(to.DepartureDate)}, hoàn "
            + $"{Money(refund)}, phí {Money(choice.Fee)}."
            + (item.BalanceDue > 0 ? $" Còn nợ {Money(choice.BalanceAfter)}." : "");
        await session.InsertBookingChangeAsync(new NewBookingChange(bookingId, BookingChangeType.DateChange, 0,
            -refund, choice.Fee, refundId, summary, reason, access.UserId, from.Id, to.Id), ct);
        await session.WriteAuditAsync(await accessService.AuditAsync(access, AuditActions.BookingDateChange,
            AuditEntities.Booking, ResourceId.Format(bookingId), item.SellingBranchId,
            reason is null ? $"{summary} Đơn #{bookingId}." : $"{summary} Đơn #{bookingId}. Lý do: {reason}",
            [new AuditChange("departure", ResourceId.Format(from.Id), ResourceId.Format(to.Id))], ct), ct);
        await session.CommitAsync(ct);
        return new Moved(refund, to.MeetingPoint, to.MeetingTime);
    }

    /// <summary>The checks of the decided options, under the locks; returns the refund staff confirmed.</summary>
    private async Task<(DateChangeOptionDto Choice, decimal Refund)> DecideAsync(
        BookingWriteSession session, LockedItem item, DepartureLockRow from, DepartureLockRow to,
        DepartureFareClass? fare, DateChangeRequest request, CancellationToken ct)
    {
        var today = clock.Today;
        var feePercent = DateChangeRules.FeePercent(from.DepartureDate, today,
            options.Value.EffectiveDateChangeTiers);
        if ((await session.LockActivePassengersAsync(item.ItemId, ct)).Any(p => p.CheckedIn))
            throw ApiException.Conflict("Đơn đã có khách check-in, không đổi ngày được.");
        var party = await PartyAsync(session, item, ct);
        var paidLeft = await PaidLeftAsync(session, item.BookingId, ct);
        var choice = Option(to, party, item, paidLeft, feePercent, today, fare);
        if (!choice.Allowed) throw ApiException.Conflict(choice.Refusal!);
        if (request.ExpectedRefund != choice.Refund)
            throw ApiException.Conflict("Số tiền hoàn đã thay đổi, vui lòng xem lại danh sách lịch.");
        var refund = request.RefundAmount ?? choice.Refund;
        // An order still owing moves by the formula only: a waived fee would lower its debt, not refund.
        if (item.BalanceDue > 0 && refund != choice.Refund)
            throw Field("refundAmount", "Đơn còn nợ: số hoàn theo công thức, không chỉnh tay ở đây.");
        if (item.BalanceDue <= 0) PaidCancellationRules.CheckAmount(refund, paidLeft - choice.NewPrice, choice.Refund);
        return (choice, refund);
    }

    private async Task<LockedItem> ManagedItemAsync(BookingWriteSession session, AdminAccess access, ulong bookingId,
        CancellationToken ct)
    {
        var item = await session.LockItemAsync(bookingId, ct) ?? throw ApiException.NotFound(NotFound);
        AdminAccessService.EnsureCanManage(access, item.SellingBranchId, NotFound);
        if (item.ServiceType != ServiceType.Tour || item.Snapshot is null || item.DepartureId is null)
            throw ApiException.Conflict("Chỉ đổi ngày được với đơn tour.");
        if (PaidCancellationRules.Refusal(item.Status, item.StartDate, clock.Today) is { } refusal)
            throw ApiException.Conflict(refusal);
        return item;
    }

    private static async Task<DateChangeParty> PartyAsync(BookingWriteSession session, LockedItem item,
        CancellationToken ct)
    {
        var counts = await session.GetTourCountsAsync(item.ItemId, ct);
        return new DateChangeParty(counts.Adults, counts.Children, counts.Infants, item.Subtotal, item.Discount);
    }

    private static async Task<decimal> PaidLeftAsync(BookingWriteSession session, ulong bookingId,
        CancellationToken ct)
    {
        var (paid, owed) = await session.LockPaymentRoomAsync(bookingId, ct);
        return paid - owed;
    }

    private async Task<Dictionary<ulong, IReadOnlyList<DepartureFareClass>>> ClassesAsync(
        BookingWriteSession session, IReadOnlyCollection<ulong> departureIds, CancellationToken ct) =>
        revenue?.Value.FareClassesEnabled == true ? await session.ReadFareClassesAsync(departureIds, ct) : [];

    /// <summary>The cheapest class open on <paramref name="d"/> for the order's travellers; null = single fare.
    /// </summary>
    private static DepartureFareClass? FareFor(DepartureLockRow d,
        IReadOnlyDictionary<ulong, IReadOnlyList<DepartureFareClass>> classes, DateChangeParty party, DateOnly today) =>
        classes.TryGetValue(d.Id, out var list)
            ? FareClassRules.Choose(list, Math.Max(0, d.Capacity - d.ReservedSeats), party.Adults + party.Children,
                d.DepartureDate, today)
            : null;

    private static DateChangeFares Fares(DepartureLockRow d, DepartureFareClass? fare)
    {
        if (fare is null) return new DateChangeFares(d.AdultPrice, d.ChildPrice, d.InfantPrice);
        var fares = FareClassRules.Fares(d.AdultPrice, d.ChildPrice, d.InfantPrice, fare.PriceRatio);
        return new DateChangeFares(fares.Adult, fares.Child, fares.Infant);
    }

    /// <summary>A candidate as the screen shows it: price rules first, then sale state and seats.</summary>
    private DateChangeOptionDto Option(DepartureLockRow d, DateChangeParty party, LockedItem item, decimal paidLeft,
        int feePercent, DateOnly today, DepartureFareClass? fare)
    {
        var option = DateChangeRules.Evaluate(party, Fares(d, fare), paidLeft, feePercent, item.SettlementValue,
            item.BalanceDue);
        var seatsLeft = Math.Max(0, d.Capacity - d.ReservedSeats);
        var refusal = option.Refusal
            ?? DepositRules.DateChangeRefusal(options.Value.Deposit, d.DepartureDate, today, option.Balance)
            ?? (option.Balance > 0 && d.NonRefundable
                ? "Lịch giá ưu đãi chỉ nhận đơn đã thanh toán đủ: vui lòng thanh toán phần còn lại trước." : null)
            ?? (!DepartureSales.IsOnSale(d.Status, d.DepartureDate, d.SalesCloseDays, today)
                ? "Lịch này đã ngừng nhận khách." : null)
            ?? (seatsLeft < party.Adults + party.Children ? $"Không đủ chỗ (còn {seatsLeft})." : null);
        return new DateChangeOptionDto(ResourceId.Format(d.Id), d.DepartureDate, d.ReturnDate, d.DepartureFrom,
            seatsLeft, option.NewPrice, feePercent, option.Fee, option.Refund, refusal is null, refusal, option.Balance);
    }

    private static BookingSnapshot NewSnapshot(LockedItem item, DepartureLockRow to, TourCounts counts,
        DepartureFareClass? fare)
    {
        var fares = Fares(to, fare);
        var quote = BookingPricing.ForTour(fares.Adult, fares.Child, counts.Adults, counts.Children,
            fares.Infant, counts.Infants);
        return item.Snapshot! with
        {
            StartDate = to.DepartureDate, EndDate = to.ReturnDate, PriceLines = quote.Lines,
            NonRefundable = item.Snapshot.NonRefundable || to.NonRefundable,
        };
    }

    private static async Task<ulong?> QueueRefundAsync(BookingWriteSession session, LockedItem item, decimal refund,
        decimal policy, ulong actorId, CancellationToken ct)
    {
        if (refund <= 0) return null;
        var (paid, owed) = await session.LockPaymentRoomAsync(item.BookingId, ct);
        RefundApprovalRules.EnsureWithinPayment(paid, owed, refund);
        await session.InsertRefundAsync(item.BookingId, item.ItemId, refund, "Đổi ngày khởi hành, hoàn chênh lệch",
            policy, actorId, ct);
        return await session.LastInsertIdAsync(ct);
    }

    private static string Day(DateOnly date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    private static string Money(decimal amount) =>
        amount.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " ₫";

    private static ApiValidationException Field(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });
}
