using MySqlConnector;
using TravelHub.Api.Data;

namespace TravelHub.Api.Features.Promotions;

/// <summary>The promotion row and its targets, read the same way by bookings, the preview and the admin.</summary>
public static class PromotionSql
{
    public const string Select = """
        SELECT id, code, title, discount_type, discount_value, min_order_total, max_discount_amount, start_at,
            end_at, quota, used_count, per_customer_limit, status
        FROM promotions
        """;

    public static PromotionRow Read(MySqlDataReader r, IReadOnlyList<PromotionTarget> targets) => new(
        r.GetUInt64("id"), r.GetString("code"), r.GetString("discount_type"), r.GetDecimal("discount_value"),
        r.GetNullableDecimal("min_order_total"), r.GetNullableDecimal("max_discount_amount"),
        r.GetUtcDateTime("start_at"), r.GetUtcDateTime("end_at"), r.GetNullableInt("quota"),
        r.GetInt32("used_count"), r.GetNullableInt("per_customer_limit"), r.GetString("status"), targets,
        r.GetString("title"));

    public static async Task<IReadOnlyList<PromotionTarget>> TargetsAsync(MySqlConnection connection,
        MySqlTransaction? transaction, ulong promotionId, CancellationToken ct)
    {
        await using var command = new MySqlCommand(
            "SELECT service_type, target_id FROM promotion_targets WHERE promotion_id = @id ORDER BY id",
            connection, transaction);
        command.Parameters.AddWithValue("@id", promotionId);
        return await command.ReadAllAsync(r => new PromotionTarget(r.GetString("service_type"),
            r.IsDBNull(r.GetOrdinal("target_id")) ? null : r.GetUInt64("target_id")), ct);
    }

    /// <summary>Uses of a promotion one customer still holds (given-back uses do not count).</summary>
    public static async Task<int> LiveUsesAsync(MySqlConnection connection, MySqlTransaction? transaction,
        ulong promotionId, ulong customerId, CancellationToken ct)
    {
        await using var command = new MySqlCommand("""
            SELECT COUNT(*) FROM promotion_redemptions
            WHERE promotion_id = @promotion AND customer_id = @customer AND released_at IS NULL
            """, connection, transaction);
        command.Parameters.AddWithValue("@promotion", promotionId);
        command.Parameters.AddWithValue("@customer", customerId);
        return Convert.ToInt32(await command.ExecuteScalarAsync(ct));
    }
}
