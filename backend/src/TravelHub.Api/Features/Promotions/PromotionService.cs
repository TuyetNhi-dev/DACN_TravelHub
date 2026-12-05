using MySqlConnector;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Promotions;

/// <param name="Amount">The order total the page shows; display only, the booking recomputes it.</param>
public sealed record PromotionCheckQuery(string? Code, string? ServiceType, string? TourId, decimal? Amount);

/// <summary>Discount is 0 and Message set when the code does not apply.</summary>
public sealed record PromotionCheckDto(string Code, decimal Discount, string? Message);

/// <summary>
/// "Áp dụng mã" before booking: what the code would take off an order of this amount, for this customer. Only a
/// preview; the booking transaction checks the locked row again and is the only place a use is taken.
/// </summary>
public sealed class PromotionService(MySqlConnectionFactory connections, VietnamClock clock)
{
    private const int MaxCodeLength = 60;

    public async Task<PromotionCheckDto> CheckAsync(ulong customerId, PromotionCheckQuery query, CancellationToken ct)
    {
        var (code, serviceType, tourId, amount) = Validate(query);
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand(PromotionSql.Select + " WHERE code = @code", connection);
        command.Parameters.AddWithValue("@code", code);
        var promo = await command.ReadSingleAsync(r => PromotionSql.Read(r, []), ct);
        if (promo is null) return new PromotionCheckDto(code, 0, "Mã giảm giá không tồn tại.");
        var targets = await PromotionSql.TargetsAsync(connection, null, promo.Id, ct);
        var uses = await PromotionSql.LiveUsesAsync(connection, null, promo.Id, customerId, ct);
        var check = PromotionRules.Evaluate(promo with { Targets = targets }, serviceType, tourId, amount, uses,
            clock.UtcNow);
        return new PromotionCheckDto(code, check.Discount, check.Problem);
    }

    private static (string Code, string ServiceType, ulong? TourId, decimal Amount) Validate(PromotionCheckQuery q)
    {
        var code = PromotionRules.Normalize(q.Code);
        var errors = new ValidationErrors();
        errors.AddIf(code is null || code.Length > MaxCodeLength, "code", "Vui lòng nhập mã giảm giá.");
        errors.AddIf(q.ServiceType is null || !ServiceType.All.Contains(q.ServiceType), "serviceType",
            "Loại dịch vụ không hợp lệ.");
        errors.AddIf(q.Amount is null or <= 0, "amount", "Số tiền không hợp lệ.");
        ulong? tourId = ResourceId.TryParse(q.TourId, out var id) ? id : null;
        errors.ThrowIfAny();
        return (code!, q.ServiceType!, tourId, q.Amount!.Value);
    }
}

public static class PromotionEndpoints
{
    public static void MapPromotionEndpoints(this IEndpointRouteBuilder app)
    {
        // Signed in (the per-customer limit needs the account) and rate limited like bookings, so codes
        // cannot be guessed by trying many of them.
        app.MapGet("/api/promotions/check", async ([AsParameters] PromotionCheckQuery query, HttpContext http,
                PromotionService service, CancellationToken ct) =>
                Results.Ok(new ItemResponse<PromotionCheckDto>(
                    await service.CheckAsync(http.GetRequiredUserId(), query, ct))))
            .WithTags("Promotions").RequireAuthorization()
            .RequireRateLimiting(BookingEndpoints.CreateRateLimitPolicy);
    }
}
