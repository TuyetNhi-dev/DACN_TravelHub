using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;

namespace TravelHub.Api.Features.Hotels;

public sealed class HotelService(HotelRepository repository, VietnamClock clock)
{
    public Task<IReadOnlyList<HotelSummaryDto>> ListAsync(HotelSearchQuery query, CancellationToken ct) =>
        repository.ListAsync(HotelSearchRules.Parse(query, clock.Today), ct);

    public Task<(IReadOnlyList<HotelSummaryDto> Rows, int Total)> ListPagedAsync(
        HotelSearchQuery query, int page, int pageSize, CancellationToken ct) =>
        repository.ListPagedAsync(HotelSearchRules.Parse(query, clock.Today), (page - 1) * pageSize, pageSize, ct);

    public async Task<HotelDetailDto> GetAsync(string rawId, HotelStayQuery stay, CancellationToken ct)
    {
        var id = ResourceId.Parse(rawId, "id");
        var window = HotelSearchRules.ParseWindow(stay, clock.Today);
        var hotel = await repository.FindActiveAsync(id, window, ct)
            ?? throw ApiException.NotFound("Khách sạn không tồn tại hoặc đã ngừng hợp tác.");
        var rooms = await repository.ListRoomTypesAsync(id, window, ct);
        var amenities = await repository.ListAmenitiesAsync(id, ct);
        var rules = await repository.FindHouseRulesAsync(id, ct);
        return new HotelDetailDto(hotel, rooms, amenities, rules);
    }
}
