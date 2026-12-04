using System.Globalization;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;

namespace TravelHub.Api.Features.Admin.Hotels;

/// <summary>Server-side rules of the hotel editor. Pure, so every rule is unit-tested.</summary>
public static class AdminHotelValidator
{
    public const int MaxDescription = 5000;
    public const int MaxAddress = 400;
    public const int MaxTerms = 2000;
    public const int MaxGuests = 20;
    public const decimal MaxNightlyPrice = 1_000_000_000m;

    public static ValidHotel Hotel(SaveHotelRequest request)
    {
        var errors = new ValidationErrors();
        var name = request.Name?.Trim() ?? "";
        errors.AddIf(name.Length is < 2 or > 255, "name", "Tên khách sạn cần từ 2 đến 255 ký tự.");
        var location = ResourceId.TryParse(request.LocationId, out var id) ? id : 0;
        errors.AddIf(location == 0, "locationId", "Vui lòng chọn thành phố.");
        var address = Optional(request.Address);
        errors.AddIf(address?.Length > MaxAddress, "address", $"Địa chỉ tối đa {MaxAddress} ký tự.");
        var description = Optional(request.Description);
        errors.AddIf(description?.Length > MaxDescription, "description", $"Mô tả tối đa {MaxDescription} ký tự.");
        errors.AddIf(request.StarRating is < 1 or > 5, "starRating", "Hạng sao từ 1 đến 5.");
        var status = request.Status ?? AdminHotelStatus.Active;
        errors.AddIf(!AdminHotelStatus.All.Contains(status), "status", "Trạng thái không hợp lệ.");
        errors.ThrowIfAny();
        return new ValidHotel(name, location, address, description, request.StarRating, status);
    }

    public static ValidRoomType RoomType(SaveRoomTypeRequest request)
    {
        var errors = new ValidationErrors();
        var name = request.Name?.Trim() ?? "";
        errors.AddIf(name.Length is < 2 or > 160, "name", "Tên loại phòng cần từ 2 đến 160 ký tự.");
        var guests = request.MaxGuests ?? 0;
        errors.AddIf(guests is < 1 or > MaxGuests, "maxGuests", $"Số khách tối đa từ 1 đến {MaxGuests}.");
        var description = Optional(request.Description);
        errors.AddIf(description?.Length > MaxDescription, "description", $"Mô tả tối đa {MaxDescription} ký tự.");
        errors.ThrowIfAny();
        return new ValidRoomType(name, guests, description);
    }

    public static ValidHotelOffer Offer(SaveHotelOfferRequest request)
    {
        var errors = new ValidationErrors();
        errors.AddIf(request.ValidFrom is null, "validFrom", "Vui lòng chọn ngày bắt đầu.");
        errors.AddIf(request.ValidTo is null, "validTo", "Vui lòng chọn ngày kết thúc.");
        errors.AddIf(request.ValidFrom is { } from && request.ValidTo is { } to && to < from, "validTo",
            "Ngày kết thúc phải từ ngày bắt đầu trở đi.");
        var price = request.NightlyPrice ?? 0;
        errors.AddIf(price is <= 0 or > MaxNightlyPrice, "nightlyPrice", "Giá mỗi đêm phải lớn hơn 0.");
        var terms = Optional(request.Terms);
        errors.AddIf(terms?.Length > MaxTerms, "terms", $"Điều kiện tối đa {MaxTerms} ký tự.");
        var status = request.Status ?? HotelOfferStatus.Active;
        errors.AddIf(!HotelOfferStatus.Settable.Contains(status), "status", "Trạng thái không hợp lệ.");
        errors.ThrowIfAny();
        return new ValidHotelOffer(request.ValidFrom!.Value, request.ValidTo!.Value, price, terms,
            request.IsNonRefundable ?? false, status);
    }

    /// <summary>
    /// The first stored range sharing a night with the new one. Dates are inclusive on both ends, as the customer
    /// search reads them (valid_from ≤ first night, valid_to ≥ last night): 1–10 and 11–20 do not overlap.
    /// </summary>
    public static OfferRange? FindOverlap(IEnumerable<OfferRange> stored, DateOnly from, DateOnly to,
        ulong? editedId) =>
        stored.Where(range => range.Id != editedId)
            .OrderBy(range => range.ValidFrom)
            .FirstOrDefault(range => range.ValidFrom <= to && from <= range.ValidTo);

    public static string OverlapMessage(OfferRange range) =>
        $"Khoảng ngày bị chồng với giá đang có từ {DisplayDate(range.ValidFrom)} đến {DisplayDate(range.ValidTo)}.";

    public static string DisplayDate(DateOnly date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
