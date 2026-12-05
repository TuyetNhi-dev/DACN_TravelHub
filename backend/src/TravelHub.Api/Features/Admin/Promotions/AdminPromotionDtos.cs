using System.Text.RegularExpressions;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Promotions;

namespace TravelHub.Api.Features.Admin.Promotions;

public sealed record AdminPromotionQuery(string? Q, string? Status, int? Page, int? PageSize);

/// <summary>A mã giảm giá; StartDate/EndDate are Vietnamese days, both included.</summary>
public sealed record AdminPromotionDto(string Id, string Code, string Title, string DiscountType,
    decimal DiscountValue, decimal? MinOrderTotal, decimal? MaxDiscountAmount, DateOnly StartDate, DateOnly EndDate,
    int? Quota, int UsedCount, int? PerCustomerLimit, string Status, IReadOnlyList<string> ServiceTypes,
    IReadOnlyList<string> TourCodes, bool CanEdit);

public sealed record SavePromotionRequest(string? Code, string? Title, string? DiscountType, decimal? DiscountValue,
    decimal? MinOrderTotal, decimal? MaxDiscountAmount, DateOnly? StartDate, DateOnly? EndDate, int? Quota,
    int? PerCustomerLimit, string? Status, IReadOnlyList<string>? ServiceTypes, IReadOnlyList<string>? TourCodes);

public sealed record ValidPromotion(string Code, string Title, string DiscountType, decimal DiscountValue,
    decimal? MinOrderTotal, decimal? MaxDiscountAmount, DateOnly StartDate, DateOnly EndDate, int? Quota,
    int? PerCustomerLimit, string Status, IReadOnlyList<string> ServiceTypes, IReadOnlyList<string> TourCodes);

/// <summary>Server rules of the promotion editor. Pure, so every rule is unit-tested.</summary>
public static partial class AdminPromotionValidator
{
    public const decimal MaxFixedDiscount = 100_000_000m;
    public const int MaxPerCustomer = 100;
    public const int MaxTours = 50;

    public static ValidPromotion Promotion(SavePromotionRequest r)
    {
        var errors = new ValidationErrors();
        var code = PromotionRules.Normalize(r.Code) ?? "";
        errors.AddIf(!CodePattern().IsMatch(code), "code", "Mã gồm 4–30 chữ in hoa hoặc số, ví dụ TET2027.");
        var title = r.Title?.Trim() ?? "";
        errors.AddIf(title.Length is < 3 or > 200, "title", "Tên chương trình cần từ 3 đến 200 ký tự.");
        var type = r.DiscountType ?? "";
        errors.AddIf(!DiscountType.All.Contains(type), "discountType", "Chọn giảm theo % hoặc số tiền.");
        var value = r.DiscountValue ?? 0;
        errors.AddIf(type == DiscountType.Percent && value is < 1 or > 100, "discountValue", "Giảm từ 1% đến 100%.");
        errors.AddIf(type == DiscountType.Fixed && value is <= 0 or > MaxFixedDiscount, "discountValue",
            "Số tiền giảm không hợp lệ.");
        errors.AddIf(r.MinOrderTotal is < 0, "minOrderTotal", "Đơn tối thiểu không hợp lệ.");
        errors.AddIf(r.MaxDiscountAmount is <= 0, "maxDiscountAmount", "Mức giảm tối đa phải lớn hơn 0.");
        errors.AddIf(r.StartDate is null || r.EndDate is null || r.EndDate < r.StartDate, "endDate",
            "Chọn ngày bắt đầu và ngày kết thúc (từ ngày bắt đầu trở đi).");
        errors.AddIf(r.Quota is < 1, "quota", "Tổng lượt dùng phải từ 1 (để trống nếu không giới hạn).");
        errors.AddIf(r.PerCustomerLimit is < 1 or > MaxPerCustomer, "perCustomerLimit",
            $"Mỗi khách từ 1 đến {MaxPerCustomer} lần (để trống nếu không giới hạn).");
        var status = r.Status ?? PromotionStatus.Draft;
        errors.AddIf(!PromotionStatus.All.Contains(status), "status", "Trạng thái không hợp lệ.");
        var (services, tours) = Targets(r, errors);
        errors.ThrowIfAny();
        // A cap only makes sense on a percent; a fixed discount is its own cap.
        var cap = type == DiscountType.Percent ? r.MaxDiscountAmount : null;
        return new ValidPromotion(code, title, type, value, r.MinOrderTotal, cap, r.StartDate!.Value,
            r.EndDate!.Value, r.Quota, r.PerCustomerLimit, status, services, tours);
    }

    /// <summary>Services to cover and, for tours, the tour codes that replace "every tour" when listed.</summary>
    private static (IReadOnlyList<string> Services, IReadOnlyList<string> TourCodes) Targets(
        SavePromotionRequest r, ValidationErrors errors)
    {
        var services = (r.ServiceTypes ?? []).Distinct().ToList();
        errors.AddIf(services.Count == 0 || services.Any(s => !ServiceType.All.Contains(s)), "serviceTypes",
            "Chọn ít nhất một dịch vụ áp dụng.");
        var tours = (r.TourCodes ?? []).Select(c => c.Trim().ToUpperInvariant()).Where(c => c.Length > 0)
            .Distinct().ToList();
        errors.AddIf(tours.Count > MaxTours, "tourCodes", $"Tối đa {MaxTours} tour.");
        errors.AddIf(tours.Count > 0 && !services.Contains(ServiceType.Tour), "tourCodes",
            "Chọn dịch vụ Tour trước khi giới hạn theo tour.");
        return (services, tours);
    }

    [GeneratedRegex("^[A-Z0-9]{4,30}$")]
    private static partial Regex CodePattern();
}
