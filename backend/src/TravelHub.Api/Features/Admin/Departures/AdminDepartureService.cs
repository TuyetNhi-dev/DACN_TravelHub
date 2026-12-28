using System.Globalization;
using Microsoft.Extensions.Options;
using MySqlConnector;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Admin.Tours;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.RevenueManagement;
using A = TravelHub.Api.Features.Admin.Audit.AuditActions;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Admin.Departures;

public sealed record AdminDepartureQuery(string? Scope, string? TourId, DateOnly? From, DateOnly? To,
    string? Status, int? Page, int? PageSize, string? BranchId = null, bool? AtRisk = null);

/// <summary>Departure calendar. Changes need a branch manager or admin of the branch running the departure.</summary>
/// <param name="revenue">With <paramref name="fareClasses"/>, null where a test builds the service by hand.</param>
public sealed class AdminDepartureService(AdminAccessService accessService, AdminDepartureRepository repository,
    DepartureCancellation cancellation, DepartureCompletion completion, VietnamClock clock,
    BookingEmailNotifier emails, IOptions<RevenueManagementOptions>? revenue = null,
    FareClassRepository? fareClasses = null)
{
    public const int DefaultPageSize = 30;
    private const int MissingReference = 1452;
    private const string NotFound = "Không tìm thấy lịch khởi hành.";

    public async Task<(IReadOnlyList<AdminDepartureDto> Rows, int Total)> ListAsync(Account account,
        AdminDepartureQuery query, CancellationToken ct)
    {
        var (access, scope) = await accessService.SelectAsync(account, query.Scope, ct);
        var errors = new ValidationErrors();
        errors.AddIf(query.TourId is not null && !ResourceId.TryParse(query.TourId, out _), "tourId", "Mã tour sai.");
        errors.AddIf(query.BranchId is not null && !ResourceId.TryParse(query.BranchId, out _), "branchId",
            "Mã chi nhánh sai.");
        errors.AddIf(query.Status is not null && !DepartureStatus.All.Contains(query.Status), "status",
            "Trạng thái lọc không hợp lệ.");
        errors.ThrowIfAny();
        ulong? tourId = query.TourId is null ? null : ResourceId.Parse(query.TourId, "tourId");
        var size = Math.Clamp(query.PageSize ?? DefaultPageSize, 1, 100);
        ulong? branchId = query.BranchId is null ? null : ResourceId.Parse(query.BranchId, "branchId");
        var (rows, total) = await repository.ListAsync(new AdminDepartureFilter(tourId, query.From, query.To,
            query.Status, branchId, query.AtRisk == true), scope, (Math.Max(1, query.Page ?? 1) - 1) * size, size, ct);
        var protecting = await ProtectingAsync(rows.Select(r => r.Departure).ToList(), ct);
        return (rows.Select(r => r.Departure with
        {
            CanEdit = access.Manage.Covers(r.BranchId), ProtectingHighFares = protecting.Contains(r.Departure.Id),
        }).ToList(), total);
    }

    /// <summary>Departures where a class is closed by its limit ("Đang giữ chỗ cho giá cao"); only when seats are
    /// really sold by class, since the suggestion alone closes nothing.</summary>
    private async Task<HashSet<string>> ProtectingAsync(IReadOnlyList<AdminDepartureDto> rows, CancellationToken ct)
    {
        if (revenue?.Value.FareClassesEnabled != true || fareClasses is null || rows.Count == 0) return [];
        var today = clock.Today;
        var classes = await fareClasses.ListAsync(rows.Select(r => ResourceId.Parse(r.Id, "id")).ToList(), ct);
        return rows.Where(r => DepartureSales.IsOnSale(r.Status, r.DepartureDate, r.SalesCloseDays, today)
                && classes.TryGetValue(ResourceId.Parse(r.Id, "id"), out var list)
                && FareClassRules.IsProtecting(list, Math.Max(0, r.Capacity - r.ReservedSeats), r.DepartureDate, today))
            .Select(r => r.Id).ToHashSet();
    }

    public async Task<AdminDepartureDto> CreateAsync(Account account, string rawTourId, CreateDepartureRequest request,
        CancellationToken ct)
    {
        var errors = new ValidationErrors();
        DepartureRules.AddFutureDate(request.DepartureDate, clock.Today, "departureDate", errors);
        var result = await InsertAsync(account, rawTourId, request.Terms, (request.MeetingPoint, request.MeetingTime),
            errors, _ => request.DepartureDate is { } day ? [day] : [], A.DepartureCreate, ct);
        if (result.SkippedDates.Count > 0)
            throw ApiException.Conflict("Tour đã có lịch khởi hành ngày này từ cùng điểm khởi hành.");
        var (rows, _) = await repository.ListAsync(new AdminDepartureFilter(ResourceId.Parse(rawTourId, "tourId"),
            request.DepartureDate, request.DepartureDate, null), ScopeSet.Everything, 0, 20, ct);
        var location = Id(request.DepartureLocationId!);
        return rows.First(r => Id(r.Departure.DepartureLocationId) == location).Departure with { CanEdit = true };
    }

    public Task<BulkDeparturesResultDto> CreateWeeklyAsync(Account account, string rawTourId,
        BulkDeparturesRequest request, CancellationToken ct) =>
        InsertAsync(account, rawTourId, request.Terms, (request.MeetingPoint, request.MeetingTime),
            new ValidationErrors(), errors => DepartureRules.WeeklyDates(request, clock.Today, errors),
            A.DepartureBulkCreate, ct);

    public async Task<AdminDepartureDto> UpdateAsync(Account account, string rawId, UpdateDepartureRequest request,
        CancellationToken ct)
    {
        var (access, current) = await ManagedAsync(account, rawId, ct);
        DepartureRules.EnsureEditable(current.Status);
        var errors = new ValidationErrors();
        var terms = DepartureRules.Terms(new DepartureTermsInput(current.DepartureLocationId,
            request.OperatingBranchId, request.Capacity, request.MinGuests, request.AdultPrice, request.ChildPrice,
            request.InfantPrice, request.IsNonRefundable, request.SalesCloseDays), errors);
        var meeting = DepartureRules.Meeting(request.MeetingPoint, request.MeetingTime, errors);
        errors.ThrowIfAny();
        DepartureRules.EnsureCapacityCoversReserved(terms.Capacity, current.ReservedSeats);
        if (Id(current.BranchId) != terms.OperatingBranchId)
            await accessService.RequireManagedBranchAsync(access, terms.OperatingBranchId, ct);
        var audit = await accessService.AuditAsync(access, A.DepartureUpdate, AuditEntities.Departure, current.Id,
            terms.OperatingBranchId, $"Sửa lịch {current.TourCode} ngày {Day(current.DepartureDate)}",
            AuditChanges.Diff(Fields(current), Fields(terms, meeting)), ct);
        // The UPDATE re-checks both seats and status: someone may have sold seats or started the trip meanwhile.
        if (!await repository.UpdateAsync(Id(current.Id), terms, meeting, audit, ct))
            throw ApiException.Conflict("Lịch vừa thay đổi (đã có thêm chỗ được đặt hoặc lịch đã chạy), hãy tải lại.");
        if (DepartureRules.MeetingChanged(current.MeetingPoint, current.MeetingTime, meeting))
            await NotifyMeetingChangeAsync(Id(current.Id), meeting, ct);
        return await GetAsync(access, current.Id, ct);
    }

    /// <summary>
    /// After the change is committed, one email per paid order. The notifier logs a failed send and never throws,
    /// so a mail problem cannot undo or fail the edit.
    /// </summary>
    private async Task NotifyMeetingChangeAsync(ulong departureId, MeetingPlan meeting, CancellationToken ct)
    {
        foreach (var bookingId in await repository.ListPaidBookingIdsAsync(departureId, ct))
            await emails.SendMeetingChangedAsync(bookingId, meeting, ct);
    }

    public async Task<AdminDepartureDto> SetStatusAsync(Account account, string rawId, DepartureStatusRequest request,
        CancellationToken ct)
    {
        var (access, current) = await ManagedAsync(account, rawId, ct);
        var status = request.Status ?? "";
        var reason = DepartureRules.CheckTransition(current.Status, request.Status, current.DepartureDate,
            current.ReturnDate, clock.Today, request.Reason, current.PaidGuests, current.MinGuests);
        var audit = await accessService.AuditAsync(access, A.DepartureStatus, AuditEntities.Departure, current.Id,
            Id(current.BranchId), StatusSummary(current, status, reason),
            [new AuditChange("status", current.Status, status)], ct);
        // Every path re-checks the old status, so two staff acting at once cannot both move the departure.
        var changed = status switch
        {
            DepartureStatus.Cancelled => await cancellation.CancelAsync(Id(current.Id), current.Status, reason!,
                audit, (item, paid) => OrderAuditAsync(access, current, item, paid, ct), ct),
            DepartureStatus.Completed => await completion.CompleteAsync(Id(current.Id), current.Status, audit,
                item => CompletedOrderAuditAsync(access, current, item, ct), ct),
            // Guaranteeing without a reason is only allowed at the minimum: the UPDATE counts paid guests again.
            DepartureStatus.Guaranteed => await repository.SetStatusAsync(Id(current.Id), current.Status, status,
                null, audit, ct, requireMinimum: reason is null),
            _ => await repository.SetStatusAsync(Id(current.Id), current.Status, status, null, audit, ct),
        };
        if (!changed) throw ApiException.Conflict("Lịch vừa được người khác cập nhật, hãy tải lại.");
        return await GetAsync(access, current.Id, ct);
    }

    private static string StatusSummary(AdminDepartureDto current, string status, string? reason)
    {
        var head = $"{DepartureRules.Label(status)}: lịch {current.TourCode} ngày {Day(current.DepartureDate)}";
        return status switch
        {
            DepartureStatus.Cancelled => head + $" ({current.ActiveBookings} đơn bị ảnh hưởng, "
                + $"{current.PaidBookings} đơn được hoàn 100%). Lý do: {reason}",
            DepartureStatus.Guaranteed => head + $" ({current.PaidGuests}/{current.MinGuests} khách đã thanh toán)"
                + (reason is null ? "" : $". Lý do: {reason}"),
            _ => head,
        };
    }

    /// <summary>One row per order completed with its departure, under the branch that sold it.</summary>
    private Task<AuditEntry> CompletedOrderAuditAsync(AdminAccess access, AdminDepartureDto departure,
        LockedItem item, CancellationToken ct) =>
        accessService.AuditAsync(access, A.BookingComplete, AuditEntities.Booking, ResourceId.Format(item.BookingId),
            item.SellingBranchId, $"Hoàn tất đơn cùng lịch {departure.TourCode} ngày {Day(departure.DepartureDate)}",
            [new AuditChange("status", item.Status, BookingItemStatus.Completed)], ct);

    /// <summary>One row per order closed by a cancelled departure, under the branch that sold it.</summary>
    private Task<AuditEntry> OrderAuditAsync(AdminAccess access, AdminDepartureDto departure, LockedItem item,
        bool paid, CancellationToken ct) =>
        accessService.AuditAsync(access, A.BookingCancel, AuditEntities.Booking, ResourceId.Format(item.BookingId),
            item.SellingBranchId, $"Hủy đơn vì công ty hủy lịch {departure.TourCode} ngày "
            + Day(departure.DepartureDate) + (paid ? $", hoàn 100% ({item.Total:0} đ)" : ", đơn chưa thanh toán"),
            [new AuditChange("status", item.Status, BookingItemStatus.Cancelled)], ct);

    private async Task<BulkDeparturesResultDto> InsertAsync(Account account, string rawTourId,
        DepartureTermsInput input, (string? Point, string? Time) meetingInput, ValidationErrors errors,
        Func<ValidationErrors, IReadOnlyList<DateOnly>> dates, string action, CancellationToken ct)
    {
        var access = await accessService.RequireManagerAsync(account, ct);
        var tourId = ResourceId.Parse(rawTourId, "tourId");
        var tour = await repository.FindTourAsync(tourId, ct) ?? throw ApiException.NotFound("Không tìm thấy tour.");
        var terms = DepartureRules.Terms(input, errors);
        var meeting = DepartureRules.Meeting(meetingInput.Point, meetingInput.Time, errors);
        var days = dates(errors);
        errors.ThrowIfAny();
        if (tour.Status == AdminTourStatus.Archived) throw ApiException.Conflict("Tour đã lưu trữ, không thêm lịch.");
        await accessService.RequireManagedBranchAsync(access, terms.OperatingBranchId, ct);
        var audit = await accessService.AuditAsync(access, action, AuditEntities.Departure, ResourceId.Format(tourId),
            terms.OperatingBranchId, "", null, ct);
        try
        {
            AuditEntry Audit(int created) => audit with
            {
                Summary = $"Tạo {created} lịch khởi hành cho tour {tour.Code} ({Day(days[0])} – {Day(days[^1])})",
            };
            var skipped = await repository.InsertAsync(tourId, tour.DurationDays, terms, meeting, days, Audit, ct);
            return new BulkDeparturesResultDto(days.Count - skipped.Count, skipped);
        }
        catch (MySqlException error) when (error.Number == MissingReference)
        {
            throw ApiException.BadRequest("Điểm khởi hành không tồn tại.");
        }
    }

    private async Task<(AdminAccess Access, AdminDepartureDto Departure)> ManagedAsync(Account account,
        string rawId, CancellationToken ct)
    {
        var access = await accessService.RequireManagerAsync(account, ct);
        var row = await repository.FindAsync(ResourceId.Parse(rawId, "id"), ct)
            ?? throw ApiException.NotFound(NotFound);
        AdminAccessService.EnsureCanManage(access, row.BranchId, NotFound);
        return (access, row.Departure);
    }

    private async Task<AdminDepartureDto> GetAsync(AdminAccess access, string id, CancellationToken ct)
    {
        var row = await repository.FindAsync(Id(id), ct) ?? throw ApiException.NotFound(NotFound);
        return row.Departure with { CanEdit = access.Manage.Covers(row.BranchId) };
    }

    private static Dictionary<string, object?> Fields(AdminDepartureDto d) => new()
    {
        ["operatingBranchId"] = d.BranchId, ["capacity"] = d.Capacity, ["minGuests"] = d.MinGuests,
        ["adultPrice"] = d.AdultPrice, ["childPrice"] = d.ChildPrice, ["infantPrice"] = d.InfantPrice,
        ["isNonRefundable"] = d.IsNonRefundable, ["meetingPoint"] = d.MeetingPoint, ["meetingTime"] = d.MeetingTime,
        ["salesCloseDays"] = d.SalesCloseDays,
    };

    private static Dictionary<string, object?> Fields(ValidDepartureTerms t, MeetingPlan meeting) => new()
    {
        ["operatingBranchId"] = ResourceId.Format(t.OperatingBranchId), ["capacity"] = t.Capacity,
        ["minGuests"] = t.MinGuests, ["adultPrice"] = t.AdultPrice, ["childPrice"] = t.ChildPrice,
        ["infantPrice"] = t.InfantPrice, ["isNonRefundable"] = t.IsNonRefundable, ["meetingPoint"] = meeting.Point,
        ["meetingTime"] = meeting.Time?.ToString(DepartureRules.MeetingTimeFormat, CultureInfo.InvariantCulture),
        ["salesCloseDays"] = t.SalesCloseDays,
    };

    private static string Day(DateOnly date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    private static ulong Id(string id) => ResourceId.Parse(id, "id");
}
