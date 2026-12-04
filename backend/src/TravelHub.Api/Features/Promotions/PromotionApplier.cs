using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Promotions;

public sealed record AppliedPromotion(ulong PromotionId, decimal Discount);

/// <summary>
/// Mã giảm giá on a new order, inside its booking transaction. A refused code throws 400 on "promotionCode", which
/// also rolls back whatever the transaction had reserved (tour seats, deal seats).
/// </summary>
public static class PromotionApplier
{
    public static async Task<AppliedPromotion?> CheckAsync(BookingWriteSession session, string? rawCode,
        ulong customerId, string serviceType, ulong? tourId, decimal subtotal, DateTime nowUtc, CancellationToken ct)
    {
        if (PromotionRules.Normalize(rawCode) is not { } code) return null;
        var found = await session.LockPromotionAsync(code, customerId, ct)
            ?? throw Invalid("Mã giảm giá không tồn tại.");
        var check = PromotionRules.Evaluate(found.Promotion, serviceType, tourId, subtotal, found.CustomerUses,
            nowUtc);
        return check.Problem is { } problem
            ? throw Invalid(problem)
            : new AppliedPromotion(found.Promotion.Id, check.Discount);
    }

    /// <summary>Records the use once the order exists; the promotion row is still locked, so it cannot fail.</summary>
    public static async Task RedeemAsync(BookingWriteSession session, AppliedPromotion? applied, ulong bookingId,
        ulong customerId, CancellationToken ct)
    {
        if (applied is null) return;
        if (!await session.RedeemPromotionAsync(applied.PromotionId, bookingId, customerId, applied.Discount, ct))
            throw ApiException.Conflict("Mã giảm giá vừa hết lượt sử dụng. Vui lòng đặt lại.");
    }

    private static ApiValidationException Invalid(string message) =>
        new(new Dictionary<string, string[]> { ["promotionCode"] = [message] });
}
