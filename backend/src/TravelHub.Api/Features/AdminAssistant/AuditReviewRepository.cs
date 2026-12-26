using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.AdminAssistant;

/// <summary>Read-only SQL behind "Rà soát" (admins only, so nationwide: no scope filter).</summary>
public sealed class AuditReviewRepository(MySqlConnectionFactory connections)
{
    // shortcut: the newest MaxLines audit rows of the period; aggregate in SQL if a period ever holds more.
    public const int MaxLines = 2000;
    public const int MaxRows = 500;

    public async Task<AuditReviewInput> LoadAsync(DateTime fromUtc, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        return new AuditReviewInput(await LinesAsync(connection, fromUtc, ct), await RefundsAsync(connection, fromUtc, ct),
            await DateChangesAsync(connection, fromUtc, ct));
    }

    private static async Task<IReadOnlyList<AuditLine>> LinesAsync(MySqlConnection connection, DateTime from,
        CancellationToken ct)
    {
        // Reading the group list is not a change; it stays out of the out-of-hours count.
        await using var command = new MySqlCommand("""
            SELECT * FROM (
                SELECT a.id, a.actor_user_id, u.full_name, a.action, a.entity_type, a.entity_id, a.summary,
                    CAST(a.changes AS CHAR) AS changes, a.created_at,
                    a.action = @departureUpdate AND EXISTS (
                        SELECT 1 FROM tour_booking_details td JOIN booking_items i ON i.id = td.booking_item_id
                        JOIN bookings b ON b.id = i.booking_id
                        WHERE td.tour_departure_id = CAST(a.entity_id AS UNSIGNED)
                            AND i.status IN (@confirmed, @completed) AND b.created_at < a.created_at) AS paid_departure
                FROM audit_logs a JOIN users u ON u.id = a.actor_user_id
                WHERE a.created_at >= @from AND a.action NOT IN (@manifestView, @manifestExport)
                ORDER BY a.created_at DESC LIMIT @limit) newest
            ORDER BY created_at, id
            """, connection);
        command.Parameters.AddWithValue("@from", from);
        command.Parameters.AddWithValue("@departureUpdate", AuditActions.DepartureUpdate);
        command.Parameters.AddWithValue("@confirmed", BookingItemStatus.Confirmed);
        command.Parameters.AddWithValue("@completed", BookingItemStatus.Completed);
        command.Parameters.AddWithValue("@manifestView", AuditActions.ManifestView);
        command.Parameters.AddWithValue("@manifestExport", AuditActions.ManifestExport);
        command.Parameters.AddWithValue("@limit", MaxLines);
        return await command.ReadAllAsync(r => new AuditLine(r.GetUInt64("id"), r.GetUInt64("actor_user_id"),
            r.GetString("full_name"), r.GetString("action"), r.GetString("entity_type"), r.GetString("entity_id"),
            r.GetString("summary"), r.GetNullableString("changes"), r.GetUtcDateTime("created_at"),
            Convert.ToInt32(r.GetValue(r.GetOrdinal("paid_departure"))) == 1), ct);
    }

    private static async Task<IReadOnlyList<RefundReviewRow>> RefundsAsync(MySqlConnection connection, DateTime from,
        CancellationToken ct)
    {
        await using var command = new MySqlCommand("""
            SELECT r.id, b.id AS booking_id, b.booking_code, r.amount, r.policy_amount, r.created_by_user_id,
                u.full_name, r.created_at
            FROM refunds r JOIN payments p ON p.id = r.payment_id JOIN bookings b ON b.id = p.booking_id
            JOIN users u ON u.id = r.created_by_user_id
            WHERE r.created_at >= @from AND (r.policy_amount IS NULL OR r.amount > r.policy_amount)
            ORDER BY r.created_at, r.id LIMIT @limit
            """, connection);
        command.Parameters.AddWithValue("@from", from);
        command.Parameters.AddWithValue("@limit", MaxRows);
        return await command.ReadAllAsync(r => new RefundReviewRow(r.GetUInt64("id"), r.GetId("booking_id"),
            r.GetString("booking_code"), r.GetDecimal("amount"), r.GetNullableDecimal("policy_amount"),
            r.GetUInt64("created_by_user_id"), r.GetString("full_name"), r.GetUtcDateTime("created_at")), ct);
    }

    private static async Task<IReadOnlyList<DateChangeReviewRow>> DateChangesAsync(MySqlConnection connection,
        DateTime from, CancellationToken ct)
    {
        await using var command = new MySqlCommand("""
            SELECT c.id, c.booking_id, b.booking_code, c.created_by_user_id, u.full_name, c.created_at
            FROM booking_changes c JOIN bookings b ON b.id = c.booking_id JOIN users u ON u.id = c.created_by_user_id
            WHERE c.change_type = @dateChange AND c.fee_amount = 0 AND c.created_at >= @from
            ORDER BY c.created_at, c.id LIMIT @limit
            """, connection);
        command.Parameters.AddWithValue("@dateChange", BookingChangeType.DateChange);
        command.Parameters.AddWithValue("@from", from);
        command.Parameters.AddWithValue("@limit", MaxRows);
        return await command.ReadAllAsync(r => new DateChangeReviewRow(r.GetUInt64("id"), r.GetId("booking_id"),
            r.GetString("booking_code"), r.GetUInt64("created_by_user_id"), r.GetString("full_name"),
            r.GetUtcDateTime("created_at")), ct);
    }
}
