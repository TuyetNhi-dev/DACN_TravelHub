using System.Text;
using MySqlConnector;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Promotions;

namespace TravelHub.Api.Features.Admin.Promotions;

public enum PromotionSaveResult { Saved, NotFound, QuotaBelowUsed, UnknownTour }

/// <summary>A promotion with the codes of the tours it is limited to (none: every tour, when tours apply).</summary>
public sealed record AdminPromotionRow(PromotionRow Row, IReadOnlyList<string> TourCodes);

/// <summary>Reads and writes of the promotion editor; each write runs in one transaction with its audit row.</summary>
public sealed class AdminPromotionRepository(MySqlConnectionFactory connections)
{
    /// <remarks>One targets query per row: a page holds at most 100 promotions.</remarks>
    public async Task<(IReadOnlyList<AdminPromotionRow> Rows, int Total)> ListAsync(string? text, string? status,
        int offset, int limit, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var count = new MySqlCommand { Connection = connection };
        count.CommandText = "SELECT COUNT(*) FROM promotions" + Where(text, status, count);
        var total = Convert.ToInt32(await count.ExecuteScalarAsync(ct));
        await using var command = new MySqlCommand { Connection = connection };
        command.CommandText = PromotionSql.Select + Where(text, status, command)
            + " ORDER BY start_at DESC, id DESC LIMIT @limit OFFSET @offset";
        command.Parameters.AddWithValue("@limit", limit);
        command.Parameters.AddWithValue("@offset", offset);
        var rows = await command.ReadAllAsync(r => PromotionSql.Read(r, []), ct);
        var result = new List<AdminPromotionRow>();
        foreach (var row in rows) result.Add(await WithTargetsAsync(connection, row, ct));
        return (result, total);
    }

    public async Task<AdminPromotionRow?> FindAsync(ulong id, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand(PromotionSql.Select + " WHERE id = @id", connection);
        command.Parameters.AddWithValue("@id", id);
        var row = await command.ReadSingleAsync(r => PromotionSql.Read(r, []), ct);
        return row is null ? null : await WithTargetsAsync(connection, row, ct);
    }

    private static async Task<AdminPromotionRow> WithTargetsAsync(MySqlConnection connection, PromotionRow row,
        CancellationToken ct)
    {
        var targets = await PromotionSql.TargetsAsync(connection, null, row.Id, ct);
        await using var command = new MySqlCommand("""
            SELECT t.code FROM promotion_targets pt JOIN tours t ON t.id = pt.target_id
            WHERE pt.promotion_id = @id ORDER BY t.code
            """, connection);
        command.Parameters.AddWithValue("@id", row.Id);
        var codes = await command.ReadAllAsync(r => r.GetString("code"), ct);
        return new AdminPromotionRow(row with { Targets = targets }, codes);
    }

    /// <param name="id">Null to create.</param>
    public Task<(PromotionSaveResult Result, ulong Id)> SaveAsync(ulong? id, ValidPromotion p,
        Func<ulong, AuditEntry> audit, CancellationToken ct) =>
        connections.InTransactionAsync<(PromotionSaveResult, ulong)>(async tx =>
        {
            var tourIds = await TourIdsAsync(tx, p.TourCodes, ct);
            if (tourIds.Count != p.TourCodes.Count) return (PromotionSaveResult.UnknownTour, 0);
            var values = Values(p);
            ulong saved;
            if (id is null)
                saved = await tx.InsertAsync($"INSERT INTO promotions ({Columns}, promotion_type) "
                    + $"VALUES ({Parameters}, 'coupon')", ct, values);
            else if (await tx.ExecuteAsync($"UPDATE promotions SET {Assignments} WHERE id = @id "
                         + "AND (@quota IS NULL OR @quota >= used_count)", ct, [.. values, ("@id", id)]) == 0)
                return (await ExistsAsync(tx, id.Value, ct) ? PromotionSaveResult.QuotaBelowUsed
                    : PromotionSaveResult.NotFound, 0);
            else saved = id.Value;
            await tx.ExecuteAsync("DELETE FROM promotion_targets WHERE promotion_id = @id", ct, ("@id", saved));
            foreach (var (service, target) in Targets(p.ServiceTypes, tourIds))
                await tx.ExecuteAsync("INSERT INTO promotion_targets (promotion_id, service_type, target_id) "
                    + "VALUES (@id, @service, @target)", ct, ("@id", saved), ("@service", service),
                    ("@target", target));
            await AuditLogWriter.WriteAsync(tx.Connection, tx.Inner, audit(saved), ct);
            return (PromotionSaveResult.Saved, saved);
        }, ct);

    private const string Columns = "code, title, discount_type, discount_value, min_order_total, "
        + "max_discount_amount, start_at, end_at, quota, per_customer_limit, status";
    private const string Parameters = "@code, @title, @type, @value, @min, @cap, @start, @end, @quota, @perCustomer, "
        + "@status";
    private const string Assignments = "code = @code, title = @title, discount_type = @type, discount_value = @value, "
        + "min_order_total = @min, max_discount_amount = @cap, start_at = @start, end_at = @end, quota = @quota, "
        + "per_customer_limit = @perCustomer, status = @status";

    /// <summary>Vietnamese days, both included, stored as a UTC half-open range.</summary>
    private static (string, object?)[] Values(ValidPromotion p) =>
    [
        ("@code", p.Code), ("@title", p.Title), ("@type", p.DiscountType), ("@value", p.DiscountValue),
        ("@min", p.MinOrderTotal), ("@cap", p.MaxDiscountAmount), ("@start", VietnamClock.StartOfDayUtc(p.StartDate)),
        ("@end", VietnamClock.StartOfDayUtc(p.EndDate.AddDays(1))), ("@quota", p.Quota),
        ("@perCustomer", p.PerCustomerLimit), ("@status", p.Status),
    ];

    /// <summary>One row per service; listed tours replace the whole-tour row (PromotionRules.AppliesTo).</summary>
    private static IEnumerable<(string Service, ulong? Target)> Targets(IReadOnlyList<string> services,
        IReadOnlyList<ulong> tourIds) =>
        services.SelectMany(service => service == ServiceType.Tour && tourIds.Count > 0
            ? tourIds.Select(id => (service, (ulong?)id))
            : [(service, (ulong?)null)]);

    private static async Task<IReadOnlyList<ulong>> TourIdsAsync(Transaction tx, IReadOnlyList<string> codes,
        CancellationToken ct)
    {
        if (codes.Count == 0) return [];
        var names = codes.Select((_, i) => "@t" + i).ToArray();
        await using var command = tx.Command($"SELECT id FROM tours WHERE code IN ({string.Join(", ", names)})",
            [.. codes.Select((code, i) => (names[i], (object?)code))]);
        return await command.ReadAllAsync(r => r.GetUInt64("id"), ct);
    }

    private static async Task<bool> ExistsAsync(Transaction tx, ulong id, CancellationToken ct)
    {
        await using var command = tx.Command("SELECT COUNT(*) FROM promotions WHERE id = @id", ("@id", id));
        return Convert.ToInt32(await command.ExecuteScalarAsync(ct)) > 0;
    }

    private static string Where(string? text, string? status, MySqlCommand command)
    {
        var sql = new StringBuilder(" WHERE 1 = 1");
        SqlFilter.AddIfPresent(sql, command, "status = @status", "@status", status);
        SqlFilter.AddIfPresent(sql, command, "(code LIKE @like OR title LIKE @like)", "@like",
            text is null ? null : SqlText.Contains(text));
        return sql.ToString();
    }
}
