using MySqlConnector;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Auth;
using A = TravelHub.Api.Features.Admin.Audit.AuditActions;

namespace TravelHub.Api.Features.Admin.Hotels;

/// <summary>
/// Hotel editor: hotels, room types and contract prices by date range. Nationwide operators read; nationwide
/// branch managers and admins write. Order of checks: role (403), form (400), then the objects (404/409).
/// </summary>
public sealed class AdminHotelService(AdminAccessService accessService, AdminHotelRepository repository,
    AdminHotelWriter writer, VietnamClock clock)
{
    public const int DefaultPageSize = 20;
    private const int DuplicateKey = 1062;
    private const int MissingReference = 1452;
    private const string NotFound = "Không tìm thấy khách sạn.";
    private const string RoomNotFound = "Không tìm thấy loại phòng của khách sạn này.";
    private const string OfferNotFound = "Không tìm thấy giá này của loại phòng.";

    public async Task<(IReadOnlyList<AdminHotelSummaryDto> Rows, int Total)> ListAsync(Account account,
        AdminHotelQuery query, CancellationToken ct)
    {
        await accessService.RequireNationwideViewerAsync(account, ct);
        if (query.Status is not null && !AdminHotelStatus.All.Contains(query.Status))
            throw ApiException.BadRequest("Trạng thái lọc không hợp lệ.");
        var size = Math.Clamp(query.PageSize ?? DefaultPageSize, 1, 100);
        var text = string.IsNullOrWhiteSpace(query.Query) ? null : query.Query.Trim();
        return await repository.ListAsync(text, query.Status, clock.Today,
            (Math.Max(1, query.Page ?? 1) - 1) * size, size, ct);
    }

    public async Task<AdminHotelDetailDto> GetAsync(Account account, string rawId, CancellationToken ct)
    {
        var access = await accessService.RequireNationwideViewerAsync(account, ct);
        var hotel = await LoadAsync(ResourceId.Parse(rawId, "id"), ct);
        return hotel with { CanEdit = access.CanManageNationwide };
    }

    public async Task<AdminHotelDetailDto> CreateAsync(Account account, SaveHotelRequest request,
        CancellationToken ct)
    {
        var access = await accessService.RequireNationwideManagerAsync(account, ct);
        var hotel = AdminHotelValidator.Hotel(request);
        var id = await Guard(() => writer.InsertHotelAsync(hotel,
            newId => Audit(access, A.HotelCreate, newId, $"Tạo khách sạn {hotel.Name}", null), ct));
        return await GetAsync(account, Id(id), ct);
    }

    public async Task<AdminHotelDetailDto> UpdateAsync(Account account, string rawId, SaveHotelRequest request,
        CancellationToken ct)
    {
        var access = await accessService.RequireNationwideManagerAsync(account, ct);
        var hotel = AdminHotelValidator.Hotel(request);
        var before = await LoadAsync(ResourceId.Parse(rawId, "id"), ct);
        var audit = Audit(access, A.HotelUpdate, Parse(before.Id), $"Sửa khách sạn {hotel.Name}",
            AuditChanges.Diff(Fields(before), Fields(hotel)));
        if (!await Guard(() => writer.UpdateHotelAsync(Parse(before.Id), hotel, audit, ct)))
            throw ApiException.NotFound(NotFound);
        return await GetAsync(account, before.Id, ct);
    }

    public async Task<AdminHotelDetailDto> CreateRoomTypeAsync(Account account, string rawId,
        SaveRoomTypeRequest request, CancellationToken ct)
    {
        var access = await accessService.RequireNationwideManagerAsync(account, ct);
        var room = AdminHotelValidator.RoomType(request);
        var hotel = await LoadAsync(ResourceId.Parse(rawId, "id"), ct);
        await Guard(() => writer.InsertRoomTypeAsync(Parse(hotel.Id), room, _ => Audit(access, A.RoomTypeCreate,
            Parse(hotel.Id), $"Thêm loại phòng {room.Name} cho khách sạn {hotel.Name}", null), ct));
        return await GetAsync(account, hotel.Id, ct);
    }

    public async Task<AdminHotelDetailDto> UpdateRoomTypeAsync(Account account, string rawId, string rawRoomId,
        SaveRoomTypeRequest request, CancellationToken ct)
    {
        var access = await accessService.RequireNationwideManagerAsync(account, ct);
        var room = AdminHotelValidator.RoomType(request);
        var (hotel, before) = await RoomAsync(rawId, rawRoomId, ct);
        var audit = Audit(access, A.RoomTypeUpdate, Parse(hotel.Id), $"Sửa loại phòng {room.Name} của {hotel.Name}",
            AuditChanges.Diff(Fields(before), Fields(room)));
        if (!await Guard(() => writer.UpdateRoomTypeAsync(Parse(hotel.Id), Parse(before.Id), room, audit, ct)))
            throw ApiException.NotFound(RoomNotFound);
        return await GetAsync(account, hotel.Id, ct);
    }

    public Task<AdminHotelDetailDto> CreateOfferAsync(Account account, string rawId, string rawRoomId,
        SaveHotelOfferRequest request, CancellationToken ct) =>
        SaveOfferAsync(account, rawId, rawRoomId, null, request, ct);

    public Task<AdminHotelDetailDto> UpdateOfferAsync(Account account, string rawId, string rawRoomId,
        string rawOfferId, SaveHotelOfferRequest request, CancellationToken ct) =>
        SaveOfferAsync(account, rawId, rawRoomId, rawOfferId, request, ct);

    private async Task<AdminHotelDetailDto> SaveOfferAsync(Account account, string rawId, string rawRoomId,
        string? rawOfferId, SaveHotelOfferRequest request, CancellationToken ct)
    {
        var access = await accessService.RequireNationwideManagerAsync(account, ct);
        var offer = AdminHotelValidator.Offer(request);
        var offerId = rawOfferId is null ? (ulong?)null : ResourceId.Parse(rawOfferId, "offerId");
        var (hotel, room) = await RoomAsync(rawId, rawRoomId, ct);
        var before = offerId is null ? null
            : room.Offers.FirstOrDefault(o => Parse(o.Id) == offerId) ?? throw ApiException.NotFound(OfferNotFound);
        var summary = $"{(before is null ? "Thêm" : "Sửa")} giá {room.Name} ({hotel.Name}) "
            + $"{AdminHotelValidator.DisplayDate(offer.ValidFrom)}–{AdminHotelValidator.DisplayDate(offer.ValidTo)}";
        var saved = await writer.SaveOfferAsync(Parse(hotel.Id), Parse(room.Id), offerId, offer,
            ranges => EnsureNoOverlap(ranges, offer, offerId),
            _ => Audit(access, before is null ? A.HotelOfferCreate : A.HotelOfferUpdate, Parse(hotel.Id), summary,
                AuditChanges.Diff(before is null ? new() : Fields(before), Fields(offer))), ct);
        if (saved is null) throw ApiException.NotFound(offerId is null ? RoomNotFound : OfferNotFound);
        return await GetAsync(account, hotel.Id, ct);
    }

    private static void EnsureNoOverlap(IReadOnlyList<OfferRange> ranges, ValidHotelOffer offer, ulong? offerId)
    {
        var overlap = AdminHotelValidator.FindOverlap(ranges, offer.ValidFrom, offer.ValidTo, offerId);
        if (overlap is not null) throw ApiException.Conflict(AdminHotelValidator.OverlapMessage(overlap));
    }

    private async Task<(AdminHotelDetailDto Hotel, AdminRoomTypeDto Room)> RoomAsync(string rawId, string rawRoomId,
        CancellationToken ct)
    {
        var roomId = ResourceId.Parse(rawRoomId, "roomTypeId");
        var hotel = await LoadAsync(ResourceId.Parse(rawId, "id"), ct);
        var room = hotel.RoomTypes.FirstOrDefault(r => Parse(r.Id) == roomId)
            ?? throw ApiException.NotFound(RoomNotFound);
        return (hotel, room);
    }

    private async Task<AdminHotelDetailDto> LoadAsync(ulong id, CancellationToken ct) =>
        await repository.FindAsync(id, ct) ?? throw ApiException.NotFound(NotFound);

    /// <summary>Hotels belong to no branch: the row has no branch or region, so only nationwide staff see it.</summary>
    private static AuditEntry Audit(AdminAccess access, string action, ulong hotelId, string summary,
        IReadOnlyList<AuditChange>? changes) =>
        new(access.UserId, action, AuditEntities.Hotel, Id(hotelId), null, null, summary, changes);

    /// <summary>Maps the two MySQL errors a valid form can still hit to the shared error format.</summary>
    private static async Task<T> Guard<T>(Func<Task<T>> write)
    {
        try
        {
            return await write();
        }
        catch (MySqlException error) when (error.Number == DuplicateKey)
        {
            throw ApiException.Conflict("Khách sạn đã có loại phòng trùng tên.");
        }
        catch (MySqlException error) when (error.Number == MissingReference)
        {
            throw ApiException.BadRequest("Thành phố không tồn tại.");
        }
    }

    private static Dictionary<string, object?> Fields(AdminHotelDetailDto h) => new()
    {
        ["name"] = h.Name, ["locationId"] = h.LocationId, ["address"] = h.Address, ["description"] = h.Description,
        ["starRating"] = h.StarRating, ["status"] = h.Status,
    };

    private static Dictionary<string, object?> Fields(ValidHotel h) => new()
    {
        ["name"] = h.Name, ["locationId"] = Id(h.LocationId), ["address"] = h.Address,
        ["description"] = h.Description, ["starRating"] = h.StarRating, ["status"] = h.Status,
    };

    private static Dictionary<string, object?> Fields(AdminRoomTypeDto r) =>
        new() { ["name"] = r.Name, ["maxGuests"] = r.MaxGuests, ["description"] = r.Description };

    private static Dictionary<string, object?> Fields(ValidRoomType r) =>
        new() { ["name"] = r.Name, ["maxGuests"] = r.MaxGuests, ["description"] = r.Description };

    private static Dictionary<string, object?> Fields(AdminHotelOfferDto o) => new()
    {
        ["validFrom"] = o.ValidFrom, ["validTo"] = o.ValidTo, ["nightlyPrice"] = o.NightlyPrice,
        ["terms"] = o.Terms, ["isNonRefundable"] = o.IsNonRefundable, ["status"] = o.Status,
    };

    private static Dictionary<string, object?> Fields(ValidHotelOffer o) => new()
    {
        ["validFrom"] = o.ValidFrom, ["validTo"] = o.ValidTo, ["nightlyPrice"] = o.NightlyPrice,
        ["terms"] = o.Terms, ["isNonRefundable"] = o.IsNonRefundable, ["status"] = o.Status,
    };

    private static ulong Parse(string id) => ResourceId.Parse(id, "id");
    private static string Id(ulong id) => ResourceId.Format(id);
}
