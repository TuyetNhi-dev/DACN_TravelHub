using System.Text;
using MySqlConnector;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Admin.Bookings;

public sealed record RefundQueueQuery(string? Scope, string? Status, int? Page, int? PageSize);

/// <summary>
/// One refund across all orders. CanResolve: the operator may mark it refunded or failed (branch managers and
/// admins of the selling branch; nationwide for hotel and flight orders), through the existing resolve endpoint.
/// </summary>
/// <param name="CreatedByName">Staff who queued it (migration 028); null for the customer or the system.</param>
/// <param name="RetryOfId">The failed refund this one creates again; RetriedById the refund that retried this.</param>
public sealed record RefundQueueItemDto(string Id, string BookingId, string BookingCode, string ServiceType,
    string CustomerName, decimal Amount, string Status, string? Reason, DateTime CreatedAt, string PaymentProvider,
    string? ProviderRefundId, string? BranchName, bool CanResolve, string? CreatedByName = null,
    string? ResolvedByName = null, string? RetryOfId = null, string? RetriedById = null,
    bool NeedsSecondApprover = false);

public sealed record RefundQueueRow(RefundQueueItemDto Item, ulong? BranchId);

/// <summary>Refunds of the orders in the chosen scope, oldest pending first so nothing waits forever.</summary>
public sealed class RefundQueueService(AdminAccessService accessService, RefundQueueRepository repository)
{
    public const int DefaultPageSize = 20;

    public async Task<(IReadOnlyList<RefundQueueItemDto> Rows, int Total)> ListAsync(Account account,
        RefundQueueQuery query, CancellationToken ct)
    {
        var (access, scope) = await accessService.SelectAsync(account, query.Scope, ct);
        if (query.Status is not null && !RefundStatus.All.Contains(query.Status))
            throw ApiException.BadRequest("Trạng thái lọc không hợp lệ.");
        var size = Math.Clamp(query.PageSize ?? DefaultPageSize, 1, 100);
        var (rows, total) = await repository.ListAsync(scope, query.Status, (Math.Max(1, query.Page ?? 1) - 1) * size,
            size, ct);
        return (rows.Select(r => r.Item with { CanResolve = access.Manage.Covers(r.BranchId) }).ToList(), total);
    }
}

public sealed class RefundQueueRepository(MySqlConnectionFactory connections)
{
    public async Task<(IReadOnlyList<RefundQueueRow> Rows, int Total)> ListAsync(ScopeSet scope, string? status,
        int offset, int limit, CancellationToken ct)
    {
        const string from = """
             FROM refunds r JOIN payments p ON p.id = r.payment_id JOIN bookings b ON b.id = p.booking_id
            """;
        await using var connection = await connections.OpenAsync(ct);
        await using var count = new MySqlCommand { Connection = connection };
        count.CommandText = "SELECT COUNT(*)" + from + Where(scope, status, count);
        var total = Convert.ToInt32(await count.ExecuteScalarAsync(ct));
        await using var command = new MySqlCommand { Connection = connection };
        command.CommandText = """
            SELECT r.id, b.id AS booking_id, b.booking_code, i.service_type, u.full_name, r.amount, r.status, r.reason,
                r.created_at, p.provider, r.provider_refund_id, b.selling_branch_id, br.name AS branch_name,
                creator.full_name AS created_by_name, resolver.full_name AS resolved_by_name, r.retry_of_refund_id,
                (SELECT x.id FROM refunds x WHERE x.retry_of_refund_id = r.id) AS retried_by_id, r.policy_amount,
                r.created_by_user_id
            """ + from + """
             JOIN booking_items i ON i.booking_id = b.id JOIN users u ON u.id = b.customer_id
             LEFT JOIN branches br ON br.id = b.selling_branch_id
             LEFT JOIN users creator ON creator.id = r.created_by_user_id
             LEFT JOIN users resolver ON resolver.id = r.resolved_by_user_id
            """ + Where(scope, status, command)
            + " ORDER BY r.status = 'pending' DESC, r.created_at, r.id LIMIT @limit OFFSET @offset";
        command.Parameters.AddWithValue("@limit", limit);
        command.Parameters.AddWithValue("@offset", offset);
        return (await command.ReadAllAsync(Read, ct), total);
    }

    /// <summary>Pending refunds in a scope, for the dashboard tile.</summary>
    public async Task<int> CountPendingAsync(ScopeSet scope, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        command.CommandText = "SELECT COUNT(*) FROM refunds r JOIN payments p ON p.id = r.payment_id "
            + "JOIN bookings b ON b.id = p.booking_id" + Where(scope, RefundStatus.Pending, command);
        return Convert.ToInt32(await command.ExecuteScalarAsync(ct));
    }

    /// <summary>The pending queue as one figure for the stats page: how many refunds and how much money.</summary>
    public async Task<(int Count, decimal Amount)> PendingTotalsAsync(ScopeSet scope, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        command.CommandText = "SELECT COUNT(*) AS n, COALESCE(SUM(r.amount), 0) AS amount FROM refunds r "
            + "JOIN payments p ON p.id = r.payment_id JOIN bookings b ON b.id = p.booking_id"
            + Where(scope, RefundStatus.Pending, command);
        return (await command.ReadAllAsync(r => (Convert.ToInt32(r.GetValue(0)), r.GetDecimal("amount")), ct)).Single();
    }

    private static string Where(ScopeSet scope, string? status, MySqlCommand command)
    {
        var sql = new StringBuilder(" WHERE 1 = 1");
        ScopeSql.AppendBranchFilter(sql, command, "b.selling_branch_id", scope);
        SqlFilter.AddIfPresent(sql, command, "r.status = @status", "@status", status);
        return sql.ToString();
    }

    private static RefundQueueRow Read(MySqlDataReader r) => new(new RefundQueueItemDto(r.GetId("id"),
        r.GetId("booking_id"), r.GetString("booking_code"), r.GetString("service_type"), r.GetString("full_name"),
        r.GetDecimal("amount"), r.GetString("status"), r.GetNullableString("reason"), r.GetUtcDateTime("created_at"),
        r.GetString("provider"), r.GetNullableString("provider_refund_id"), r.GetNullableString("branch_name"),
        false, r.GetNullableString("created_by_name"), r.GetNullableString("resolved_by_name"),
        OptionalId(r, "retry_of_refund_id"), OptionalId(r, "retried_by_id"),
        RefundApprovalRules.NeedsSecondPerson(r.GetDecimal("amount"), r.GetNullableDecimal("policy_amount"),
            r.IsDBNull(r.GetOrdinal("created_by_user_id")) ? null : r.GetUInt64("created_by_user_id"))),
        r.IsDBNull(r.GetOrdinal("selling_branch_id")) ? null : r.GetUInt64("selling_branch_id"));

    private static string? OptionalId(MySqlDataReader r, string column) =>
        r.IsDBNull(r.GetOrdinal(column)) ? null : r.GetId(column);
}
