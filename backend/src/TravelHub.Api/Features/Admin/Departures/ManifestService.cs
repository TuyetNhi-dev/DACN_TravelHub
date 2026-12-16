using System.Globalization;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Auth;

namespace TravelHub.Api.Features.Admin.Departures;

/// <summary>
/// Group list of a departure for every operator whose scope covers its running branch. It holds passengers' personal
/// data and health notes, so every view and export is written to audit_logs (who, which departure, how many guests;
/// never the content) before the data goes out.
/// </summary>
public sealed class ManifestService(AdminAccessService accessService, AdminDepartureRepository departures,
    ManifestRepository manifests)
{
    public async Task<ManifestDto> GetAsync(Account account, string rawId, CancellationToken ct)
    {
        var (manifest, access, branchId) = await LoadAsync(account, rawId, ct);
        await AuditAsync(access, AuditActions.ManifestView, "Xem", manifest, branchId, ct);
        return manifest;
    }

    public async Task<(byte[] Content, string FileName)> ExportAsync(Account account, string rawId,
        CancellationToken ct)
    {
        var (manifest, access, branchId) = await LoadAsync(account, rawId, ct);
        await AuditAsync(access, AuditActions.ManifestExport, "Tải file Excel", manifest, branchId, ct);
        return (ManifestExcel.Build(manifest), ManifestExcel.FileName(manifest.Departure));
    }

    private async Task<(ManifestDto Manifest, AdminAccess Access, ulong BranchId)> LoadAsync(Account account,
        string rawId, CancellationToken ct)
    {
        var access = await accessService.RequireAsync(account, ct);
        var id = ResourceId.Parse(rawId, "id");
        var row = await departures.FindAsync(id, ct);
        if (row is null || !access.View.Covers(row.BranchId))
            throw ApiException.NotFound("Không tìm thấy lịch khởi hành.");
        var bookings = await manifests.ListBookingsAsync(id, ct);
        var manifest = new ManifestDto(row.Departure with { CanEdit = access.Manage.Covers(row.BranchId) }, bookings,
            bookings.Sum(b => b.Adults + b.Children));
        return (manifest, access, row.BranchId);
    }

    private async Task AuditAsync(AdminAccess access, string action, string verb, ManifestDto manifest,
        ulong branchId, CancellationToken ct)
    {
        var departure = manifest.Departure;
        var date = departure.DepartureDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        var audit = await accessService.AuditAsync(access, action, AuditEntities.Departure, departure.Id, branchId,
            $"{verb} danh sách đoàn {departure.TourCode} khởi hành {date} ({manifest.TotalGuests} khách)", null, ct);
        await manifests.WriteAuditAsync(audit, ct);
    }
}
