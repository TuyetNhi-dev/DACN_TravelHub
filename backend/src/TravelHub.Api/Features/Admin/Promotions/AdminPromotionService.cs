using MySqlConnector;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Promotions;
using A = TravelHub.Api.Features.Admin.Audit.AuditActions;

namespace TravelHub.Api.Features.Admin.Promotions;

/// <summary>
/// Mã giảm giá editor. Codes apply to the whole site, so nationwide operators read them and nationwide branch
/// managers and admins write them. Checks: role (403), form (400), the promotion (404) and its counters (409).
/// Promotions are paused or ended, never deleted: orders keep their redemption rows.
/// </summary>
public sealed class AdminPromotionService(AdminAccessService accessService, AdminPromotionRepository repository)
{
    public const int DefaultPageSize = 20;
    private const int DuplicateKey = 1062;
    private const string NotFound = "Không tìm thấy mã giảm giá.";

    public async Task<(IReadOnlyList<AdminPromotionDto> Rows, int Total)> ListAsync(Account account,
        AdminPromotionQuery query, CancellationToken ct)
    {
        var access = await accessService.RequireNationwideViewerAsync(account, ct);
        if (query.Status is not null && !PromotionStatus.All.Contains(query.Status))
            throw ApiException.BadRequest("Trạng thái lọc không hợp lệ.");
        var size = Math.Clamp(query.PageSize ?? DefaultPageSize, 1, 100);
        var text = string.IsNullOrWhiteSpace(query.Q) ? null : query.Q.Trim();
        var (rows, total) = await repository.ListAsync(text, query.Status, (Math.Max(1, query.Page ?? 1) - 1) * size,
            size, ct);
        return (rows.Select(row => ToDto(row, access.CanManageNationwide)).ToList(), total);
    }

    public async Task<AdminPromotionDto> GetAsync(Account account, string rawId, CancellationToken ct)
    {
        var access = await accessService.RequireNationwideViewerAsync(account, ct);
        var row = await repository.FindAsync(ResourceId.Parse(rawId, "id"), ct)
            ?? throw ApiException.NotFound(NotFound);
        return ToDto(row, access.CanManageNationwide);
    }

    public Task<AdminPromotionDto> CreateAsync(Account account, SavePromotionRequest request, CancellationToken ct) =>
        SaveAsync(account, null, request, ct);

    public Task<AdminPromotionDto> UpdateAsync(Account account, string rawId, SavePromotionRequest request,
        CancellationToken ct) => SaveAsync(account, rawId, request, ct);

    private async Task<AdminPromotionDto> SaveAsync(Account account, string? rawId, SavePromotionRequest request,
        CancellationToken ct)
    {
        var access = await accessService.RequireNationwideManagerAsync(account, ct);
        var promo = AdminPromotionValidator.Promotion(request);
        ulong? id = rawId is null ? null : ResourceId.Parse(rawId, "id");
        var action = id is null ? A.PromotionCreate : A.PromotionUpdate;
        var summary = $"{(id is null ? "Tạo" : "Sửa")} mã giảm giá {promo.Code} ({promo.Title}), "
            + $"trạng thái {promo.Status}";
        (PromotionSaveResult Result, ulong Id) saved;
        try
        {
            saved = await repository.SaveAsync(id, promo, savedId => new AuditEntry(access.UserId, action,
                AuditEntities.Promotion, ResourceId.Format(savedId), null, null, summary, null), ct);
        }
        catch (MySqlException error) when (error.Number == DuplicateKey)
        {
            throw ApiException.Conflict($"Mã {promo.Code} đã tồn tại.");
        }
        return saved.Result switch
        {
            PromotionSaveResult.NotFound => throw ApiException.NotFound(NotFound),
            PromotionSaveResult.QuotaBelowUsed => throw ApiException.Conflict(
                "Tổng lượt dùng không được nhỏ hơn số lượt đã dùng."),
            PromotionSaveResult.UnknownTour => throw ApiException.BadRequest("Có mã tour không tồn tại."),
            _ => await GetAsync(account, ResourceId.Format(saved.Id), ct),
        };
    }

    /// <summary>end_at is the start of the day after the last valid Vietnamese day.</summary>
    private static AdminPromotionDto ToDto(AdminPromotionRow row, bool canEdit) =>
        ToDto(row.Row, row.TourCodes, canEdit);

    private static AdminPromotionDto ToDto(PromotionRow p, IReadOnlyList<string> tourCodes, bool canEdit) => new(
        ResourceId.Format(p.Id), p.Code,
        p.Title, p.DiscountType, p.DiscountValue, p.MinOrderTotal, p.MaxDiscountAmount,
        VietnamClock.ToVietnamDate(p.StartAtUtc), VietnamClock.ToVietnamDate(p.EndAtUtc).AddDays(-1), p.Quota,
        p.UsedCount, p.PerCustomerLimit, p.Status, p.Targets.Select(t => t.ServiceType).Distinct().ToList(),
        tourCodes, canEdit);
}
