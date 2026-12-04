using System.Globalization;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Flights;
using A = TravelHub.Api.Features.Admin.Audit.AuditActions;

namespace TravelHub.Api.Features.Admin.FlightDeals;

/// <summary>
/// Flight deals: the seat allotment SàiHành holds on a partner quote, plus pinning and switching quotes off.
/// Nationwide operators read; nationwide branch managers and admins write. Checks: role (403), form (400), then
/// the quote (404) and its locked state (409). Prices are never edited here.
/// </summary>
public sealed class AdminFlightDealService(AdminAccessService accessService, AdminFlightDealRepository repository,
    AdminFlightDealWriter writer, VietnamClock clock)
{
    public const int DefaultPageSize = 20;
    private const string NotFound = "Không tìm thấy báo giá chuyến bay.";

    public async Task<(IReadOnlyList<AdminFlightOfferDto> Rows, int Total)> ListAsync(Account account,
        AdminFlightOfferQuery query, CancellationToken ct)
    {
        var access = await accessService.RequireNationwideViewerAsync(account, ct);
        var filter = Filter(query);
        var size = Math.Clamp(query.PageSize ?? DefaultPageSize, 1, 100);
        var (rows, total) = await repository.ListAsync(filter, clock.UtcNow,
            (Math.Max(1, query.Page ?? 1) - 1) * size, size, ct);
        return (rows.Select(row => row with { CanEdit = access.CanManageNationwide }).ToList(), total);
    }

    public async Task<AdminFlightOfferDto> SetAllotmentAsync(Account account, string rawId,
        FlightAllotmentRequest request, CancellationToken ct)
    {
        var access = await accessService.RequireNationwideManagerAsync(account, ct);
        var seats = FlightDealRules.Allotment(request);
        var now = clock.UtcNow;
        return await ChangeAsync(access, rawId, state => FlightDealRules.RefuseAllotment(state, seats, now),
            "allotment_seats = @value", seats, A.FlightAllotment,
            state => (seats is null ? "Gỡ deal" : $"Đặt quỹ {seats} ghế",
                [new AuditChange("allotmentSeats", AuditChanges.Text(state.AllotmentSeats), AuditChanges.Text(seats))]),
            ct);
    }

    public async Task<AdminFlightOfferDto> SetFeaturedAsync(Account account, string rawId,
        FlightFeaturedRequest request, CancellationToken ct)
    {
        var access = await accessService.RequireNationwideManagerAsync(account, ct);
        var featured = FlightDealRules.Featured(request);
        var now = clock.UtcNow;
        return await ChangeAsync(access, rawId, state => FlightDealRules.RefuseChange(state, now),
            "is_featured = @value", featured, A.FlightFeatured,
            _ => (featured ? "Ghim nổi bật" : "Bỏ ghim nổi bật", null), ct);
    }

    public async Task<AdminFlightOfferDto> SetStatusAsync(Account account, string rawId,
        FlightOfferStatusRequest request, CancellationToken ct)
    {
        var access = await accessService.RequireNationwideManagerAsync(account, ct);
        var status = FlightDealRules.Status(request);
        var now = clock.UtcNow;
        return await ChangeAsync(access, rawId, state => FlightDealRules.RefuseChange(state, now),
            "status = @value", status, A.FlightStatus,
            _ => (status == FlightOfferStatus.Disabled ? "Tắt báo giá" : "Bật lại báo giá", null), ct);
    }

    /// <param name="describe">Summary verb and changed fields, built from the locked row.</param>
    private async Task<AdminFlightOfferDto> ChangeAsync(AdminAccess access, string rawId,
        Func<FlightOfferState, string?> refuse, string setSql, object? value, string action,
        Func<FlightOfferState, (string Verb, IReadOnlyList<AuditChange>? Changes)> describe, CancellationToken ct)
    {
        var id = ResourceId.Parse(rawId, "id");
        var before = await repository.FindAsync(id, ct) ?? throw ApiException.NotFound(NotFound);
        var found = await writer.ChangeAsync(id,
            state => { if (refuse(state) is { } reason) throw ApiException.Conflict(reason); },
            setSql, ("@value", value),
            state =>
            {
                var (verb, changes) = describe(state);
                return new AuditEntry(access.UserId, action, AuditEntities.FlightOffer, rawId, null, null,
                    $"{verb}: {Describe(before)}", changes);
            }, ct);
        if (!found) throw ApiException.NotFound(NotFound);
        var after = await repository.FindAsync(id, ct) ?? throw ApiException.NotFound(NotFound);
        return after with { CanEdit = access.CanManageNationwide };
    }

    /// <summary>"VN123 SGN–HAN 05/01/2027 07:30", departure in Vietnam time.</summary>
    private static string Describe(AdminFlightOfferDto offer) =>
        $"{offer.FlightNumber} {offer.OriginCode}–{offer.DestinationCode} "
        + VietnamClock.ToVietnamTime(offer.DepartAt).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

    private static FlightOfferFilter Filter(AdminFlightOfferQuery query)
    {
        var errors = new ValidationErrors();
        var origin = OptionalId(query.OriginId, "originId", errors);
        var destination = OptionalId(query.DestinationId, "destinationId", errors);
        errors.AddIf(query.Cabin is not null && !CabinClass.All.Contains(query.Cabin), "cabin",
            "Hạng ghế không hợp lệ.");
        errors.AddIf(query.Kind is not null && !FlightOfferKind.All.Contains(query.Kind), "kind",
            "Loại không hợp lệ.");
        errors.AddIf(query.DepartFrom > query.DepartTo, "departTo", "Ngày kết thúc phải từ ngày bắt đầu trở đi.");
        errors.ThrowIfAny();
        return new FlightOfferFilter(origin, destination,
            query.DepartFrom is { } from ? VietnamClock.StartOfDayUtc(from) : null,
            query.DepartTo is { } to ? VietnamClock.StartOfDayUtc(to.AddDays(1)) : null, query.Cabin, query.Kind);
    }

    private static ulong? OptionalId(string? raw, string field, ValidationErrors errors)
    {
        if (string.IsNullOrEmpty(raw)) return null;
        if (ResourceId.TryParse(raw, out var id)) return id;
        errors.Add(field, "Mã sân bay không hợp lệ.");
        return null;
    }
}
