using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Auth;

namespace TravelHub.Api.Features.RevenueManagement;

/// <summary>The fare classes of one departure for the forecast page, within the operator's view (404 outside it,
/// as for the departure itself). Read only.</summary>
public sealed class FareAllocationService(AdminAccessService accessService, AdminDepartureRepository departures,
    FareClassRepository fareClasses, IOptions<RevenueManagementOptions> options, VietnamClock clock)
{
    public async Task<FareAllocationDto> DetailAsync(Account account, string rawId, CancellationToken ct)
    {
        var access = await accessService.RequireAsync(account, ct);
        var id = ResourceId.Parse(rawId, "id");
        var row = await departures.FindAsync(id, ct);
        if (row is null || !access.View.Covers(row.BranchId))
            throw ApiException.NotFound("Không tìm thấy lịch khởi hành.");
        var d = row.Departure;
        var classes = (await fareClasses.ListAsync([id], ct)).GetValueOrDefault(id) ?? [];
        var sold = (await fareClasses.SoldAsync([id], ct)).GetValueOrDefault(id) ?? new Dictionary<string, int>();
        var seatsLeft = Math.Max(0, d.Capacity - d.ReservedSeats);
        return classes.Count == 0
            ? new FareAllocationDto(d.Id, options.Value.FareClassesEnabled, null, seatsLeft, [])
            : FareAllocation.Build(d.Id, classes, sold, d.AdultPrice, seatsLeft, d.DepartureDate, clock.Today,
                options.Value);
    }
}
