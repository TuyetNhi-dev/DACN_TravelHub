using System.Globalization;

namespace TravelHub.Api.Features.Promotions;

/// <summary>A target row: a whole service type, or (tours only) one tour.</summary>
public sealed record PromotionTarget(string ServiceType, ulong? TargetId);

/// <summary>A promotion as the rules see it (migration 001 + 021).</summary>
public sealed record PromotionRow(ulong Id, string Code, string DiscountType, decimal DiscountValue,
    decimal? MinOrderTotal, decimal? MaxDiscountAmount, DateTime StartAtUtc, DateTime EndAtUtc, int? Quota,
    int UsedCount, int? PerCustomerLimit, string Status, IReadOnlyList<PromotionTarget> Targets, string Title = "");

/// <summary>Discount is set when Problem is null; Problem is the Vietnamese reason the code does not apply.</summary>
public sealed record PromotionCheck(decimal Discount, string? Problem);

public static class PromotionStatus
{
    public const string Draft = "draft";
    public const string Active = "active";
    public const string Paused = "paused";
    public const string Ended = "ended";

    public static readonly IReadOnlySet<string> All = new HashSet<string> { Draft, Active, Paused, Ended };
}

public static class DiscountType
{
    public const string Fixed = "fixed";
    public const string Percent = "percent";

    public static readonly IReadOnlySet<string> All = new HashSet<string> { Fixed, Percent };
}

/// <summary>
/// Whether a mã giảm giá applies to an order and for how much. Pure: the booking transaction calls it on the
/// locked promotion row, and the "kiểm tra mã" preview calls it with the amount the page shows.
/// </summary>
public static class PromotionRules
{
    /// <summary>
    /// Every order still costs something: payment gateways refuse tiny or zero amounts, and refunds need a payment.
    /// </summary>
    public const decimal MinPayable = 10_000m;
    private const decimal Hundred = 100m;
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

    public static PromotionCheck Evaluate(PromotionRow promo, string serviceType, ulong? tourId, decimal subtotal,
        int customerUses, DateTime nowUtc)
    {
        if (Refusal(promo, serviceType, tourId, subtotal, customerUses, nowUtc) is { } problem)
            return new PromotionCheck(0, problem);
        var discount = Math.Min(Amount(promo, subtotal), subtotal - MinPayable);
        return discount > 0
            ? new PromotionCheck(discount, null)
            : new PromotionCheck(0, "Đơn quá nhỏ để áp dụng mã này.");
    }

    public static bool AppliesTo(IReadOnlyList<PromotionTarget> targets, string serviceType, ulong? tourId)
    {
        var forService = targets.Where(t => t.ServiceType == serviceType).ToList();
        if (forService.Count == 0) return false;
        // A whole-service row covers everything; otherwise the order's tour must be one of the listed tours.
        return forService.Any(t => t.TargetId is null)
            || (tourId is { } id && forService.Any(t => t.TargetId == id));
    }

    private static string? Refusal(PromotionRow promo, string serviceType, ulong? tourId, decimal subtotal,
        int customerUses, DateTime nowUtc)
    {
        if (promo.Status != PromotionStatus.Active || nowUtc < promo.StartAtUtc)
            return "Mã giảm giá chưa có hiệu lực.";
        if (nowUtc >= promo.EndAtUtc) return "Mã giảm giá đã hết hạn.";
        if (promo.Quota is { } quota && promo.UsedCount >= quota) return "Mã giảm giá đã hết lượt sử dụng.";
        if (promo.PerCustomerLimit is { } limit && customerUses >= limit)
            return "Bạn đã dùng hết số lần cho phép của mã này.";
        if (!AppliesTo(promo.Targets, serviceType, tourId)) return "Mã giảm giá không áp dụng cho dịch vụ này.";
        return promo.MinOrderTotal is { } min && subtotal < min
            ? $"Mã chỉ áp dụng cho đơn từ {min.ToString("N0", Vietnamese)} ₫."
            : null;
    }

    private static decimal Amount(PromotionRow promo, decimal subtotal)
    {
        if (promo.DiscountType == DiscountType.Fixed) return promo.DiscountValue;
        var percent = Math.Round(subtotal * promo.DiscountValue / Hundred, 0, MidpointRounding.AwayFromZero);
        return promo.MaxDiscountAmount is { } cap ? Math.Min(percent, cap) : percent;
    }

    /// <summary>Codes are typed by customers: compared without case or surrounding spaces.</summary>
    public static string? Normalize(string? code) =>
        string.IsNullOrWhiteSpace(code) ? null : code.Trim().ToUpperInvariant();
}
