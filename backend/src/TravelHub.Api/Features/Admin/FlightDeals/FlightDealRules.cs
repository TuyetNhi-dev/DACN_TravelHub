using TravelHub.Api.Common.Errors;

namespace TravelHub.Api.Features.Admin.FlightDeals;

/// <summary>
/// Rules of the deal editor. Pure, so they are unit-tested; the writer applies them to the row it has locked.
/// Seats held by unpaid orders are already counted in sold_seats (BookingWriteSession), so "sold" below means
/// sold or held.
/// </summary>
public static class FlightDealRules
{
    /// <summary>A contract allotment above this is a typo, not a deal (column is SMALLINT).</summary>
    public const int MaxAllotment = 500;

    public static int? Allotment(FlightAllotmentRequest request)
    {
        var seats = request.AllotmentSeats;
        if (seats is < 1 or > MaxAllotment)
            throw Field("allotmentSeats", $"Quỹ ghế từ 1 đến {MaxAllotment}, hoặc để trống để gỡ deal.");
        return seats;
    }

    public static bool Featured(FlightFeaturedRequest request) =>
        request.IsFeatured ?? throw Field("isFeatured", "Vui lòng chọn ghim hoặc bỏ ghim.");

    public static string Status(FlightOfferStatusRequest request) =>
        request.Status is { } status && FlightOfferStatus.Settable.Contains(status)
            ? status
            : throw Field("status", "Trạng thái không hợp lệ.");

    /// <summary>Null when the change may go ahead; otherwise the reason for a 409.</summary>
    public static string? RefuseAllotment(FlightOfferState state, int? seats, DateTime nowUtc)
    {
        if (RefuseChange(state, nowUtc) is { } departed) return departed;
        if (seats is null)
            return state.SoldSeats > 0
                ? $"Deal đã bán hoặc đang giữ {state.SoldSeats} ghế, không gỡ được. Có thể tắt deal để ngừng bán."
                : null;
        return seats < state.SoldSeats
            ? $"Quỹ ghế không được nhỏ hơn {state.SoldSeats} ghế đã bán hoặc đang giữ."
            : null;
    }

    /// <summary>Any change on a flight that has left is refused: its seats and orders are history.</summary>
    public static string? RefuseChange(FlightOfferState state, DateTime nowUtc) =>
        state.DepartAtUtc <= nowUtc ? "Chuyến bay đã khởi hành, không sửa được nữa." : null;

    private static ApiValidationException Field(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });
}
