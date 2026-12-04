using TravelHub.Api.Data;
using TravelHub.Api.Features.Promotions;

namespace TravelHub.Api.Features.Bookings;

/// <summary>Mã giảm giá inside the booking transaction: taken with the order, given back on an unpaid close.</summary>
public sealed partial class BookingWriteSession
{
    /// <summary>
    /// The promotion with this code, row-locked until the booking commits so two orders cannot both take the last use.
    /// </summary>
    public async Task<(PromotionRow Promotion, int CustomerUses)?> LockPromotionAsync(string code, ulong customerId,
        CancellationToken ct)
    {
        PromotionRow? row;
        await using (var command = Command(PromotionSql.Select + " WHERE code = @code FOR UPDATE"))
        {
            command.Parameters.AddWithValue("@code", code);
            row = await command.ReadSingleAsync(r => PromotionSql.Read(r, []), ct);
        }
        if (row is null) return null;
        var targets = await PromotionSql.TargetsAsync(connection, transaction, row.Id, ct);
        var uses = await PromotionSql.LiveUsesAsync(connection, transaction, row.Id, customerId, ct);
        return (row with { Targets = targets }, uses);
    }

    /// <summary>One more use while the quota allows it; the redemption row records the amount taken off.</summary>
    public async Task<bool> RedeemPromotionAsync(ulong promotionId, ulong bookingId, ulong customerId,
        decimal discount, CancellationToken ct)
    {
        await using var take = Command("""
            UPDATE promotions SET used_count = used_count + 1
            WHERE id = @id AND (quota IS NULL OR used_count < quota)
            """);
        take.Parameters.AddWithValue("@id", promotionId);
        if (await take.ExecuteNonQueryAsync(ct) != 1) return false;
        await using var insert = Command("""
            INSERT INTO promotion_redemptions (promotion_id, booking_id, customer_id, discount_amount)
            VALUES (@promotion, @booking, @customer, @discount)
            """);
        insert.Parameters.AddWithValue("@promotion", promotionId);
        insert.Parameters.AddWithValue("@booking", bookingId);
        insert.Parameters.AddWithValue("@customer", customerId);
        insert.Parameters.AddWithValue("@discount", discount);
        await insert.ExecuteNonQueryAsync(ct);
        return true;
    }

    /// <summary>
    /// Gives an unpaid order's use back to the quota, at most once: released_at is set only while still NULL, and
    /// the counter moves only when that row changed.
    /// </summary>
    public async Task ReleasePromotionAsync(ulong bookingId, CancellationToken ct)
    {
        await using var release = Command("""
            UPDATE promotion_redemptions SET released_at = UTC_TIMESTAMP(6)
            WHERE booking_id = @booking AND released_at IS NULL
            """);
        release.Parameters.AddWithValue("@booking", bookingId);
        if (await release.ExecuteNonQueryAsync(ct) == 0) return;
        await using var giveBack = Command("""
            UPDATE promotions p JOIN promotion_redemptions r ON r.promotion_id = p.id
            SET p.used_count = p.used_count - 1
            WHERE r.booking_id = @booking AND p.used_count > 0
            """);
        giveBack.Parameters.AddWithValue("@booking", bookingId);
        await giveBack.ExecuteNonQueryAsync(ct);
    }
}
