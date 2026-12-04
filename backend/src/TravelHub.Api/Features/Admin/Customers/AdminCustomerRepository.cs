using System.Text;
using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Auth;

namespace TravelHub.Api.Features.Admin.Customers;

/// <summary>
/// Customers are accounts with an active CUSTOMER role and no operator role: staff accounts stay on the staff page.
/// A non-global scope only reaches customers who have an order sold by one of its branches.
/// </summary>
public sealed class AdminCustomerRepository(MySqlConnectionFactory connections)
{
    private static readonly string IsCustomer = $"""
        EXISTS (SELECT 1 FROM user_role_assignments a JOIN roles r ON r.id = a.role_id
                WHERE a.user_id = u.id AND a.is_active = 1 AND r.code = '{RoleCodes.Customer}')
        AND NOT EXISTS (SELECT 1 FROM user_role_assignments a JOIN roles r ON r.id = a.role_id
                WHERE a.user_id = u.id AND a.is_active = 1
                  AND r.code IN ('{RoleCodes.Staff}', '{RoleCodes.BranchManager}', '{RoleCodes.Admin}'))
        """;

    public async Task<(IReadOnlyList<AdminCustomerSummaryDto> Rows, int Total)> ListAsync(ScopeSet scope,
        string? text, string? status, int offset, int limit, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var count = new MySqlCommand { Connection = connection };
        count.CommandText = "SELECT COUNT(*) FROM users u" + Where(scope, text, status, count, out _);
        var total = Convert.ToInt32(await count.ExecuteScalarAsync(ct));
        await using var command = new MySqlCommand { Connection = connection };
        var where = Where(scope, text, status, command, out var inScope);
        // The same scope condition (same parameters) counts the orders and decides who is listed.
        command.CommandText = $"""
            SELECT u.id, u.full_name, u.email, u.phone, u.status, u.created_at,
                (SELECT COUNT(*) FROM bookings b WHERE b.customer_id = u.id{inScope}) AS booking_count,
                (SELECT MAX(b.created_at) FROM bookings b WHERE b.customer_id = u.id{inScope}) AS last_booking_at
            FROM users u{where} ORDER BY u.created_at DESC, u.id DESC LIMIT @limit OFFSET @offset
            """;
        command.Parameters.AddWithValue("@limit", limit);
        command.Parameters.AddWithValue("@offset", offset);
        return (await command.ReadAllAsync(r => new AdminCustomerSummaryDto(r.GetId("id"), r.GetString("full_name"),
            r.GetString("email"), r.GetNullableString("phone"), r.GetString("status"), r.GetUtcDateTime("created_at"),
            r.GetInt32("booking_count"), r.GetNullableUtcDateTime("last_booking_at")), ct), total);
    }

    /// <summary>Null when the account is not a customer or, for a non-global scope, has no order in it.</summary>
    public async Task<CustomerProfileRow?> FindAsync(ulong id, ScopeSet scope, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        command.CommandText = "SELECT u.id, u.full_name, u.email, u.phone, u.status, u.created_at, "
            + "u.google_subject IS NOT NULL AS google FROM users u"
            + Where(scope, null, null, command, out _) + " AND u.id = @id";
        command.Parameters.AddWithValue("@id", id);
        return await command.ReadSingleAsync(r => new CustomerProfileRow(r.GetId("id"), r.GetString("full_name"),
            r.GetString("email"), r.GetNullableString("phone"), r.GetString("status"), r.GetUtcDateTime("created_at"),
            r.GetBoolean("google")), ct);
    }

    /// <summary>
    /// One conditional UPDATE: only a customer in the expected status changes; the audit row goes with it.
    /// </summary>
    public Task<CustomerLockResult> SetStatusAsync(ulong id, string from, string to, AuditEntry audit,
        CancellationToken ct) =>
        connections.InTransactionAsync(async tx =>
        {
            var rows = await tx.ExecuteAsync(
                $"UPDATE users u SET u.status = @to WHERE u.id = @id AND u.status = @from AND {IsCustomer}", ct,
                ("@to", to), ("@id", id), ("@from", from));
            if (rows > 0)
            {
                await AuditLogWriter.WriteAsync(tx.Connection, tx.Inner, audit, ct);
                return CustomerLockResult.Changed;
            }
            await using var probe = tx.Command($"SELECT COUNT(*) FROM users u WHERE u.id = @id AND {IsCustomer}",
                ("@id", id));
            return Convert.ToInt32(await probe.ExecuteScalarAsync(ct)) == 0
                ? CustomerLockResult.NotCustomer
                : CustomerLockResult.WrongStatus;
        }, ct);

    /// <param name="inScope">" AND b.selling_branch_id IN (…)" for order subqueries; empty for a global scope.</param>
    private static string Where(ScopeSet scope, string? text, string? status, MySqlCommand command,
        out string inScope)
    {
        var branchFilter = new StringBuilder();
        ScopeSql.AppendBranchFilter(branchFilter, command, "b.selling_branch_id", scope);
        inScope = branchFilter.ToString();
        var sql = new StringBuilder(" WHERE ").Append(IsCustomer);
        if (!scope.IsGlobal)
            sql.Append(" AND EXISTS (SELECT 1 FROM bookings b WHERE b.customer_id = u.id").Append(inScope).Append(')');
        SqlFilter.AddIfPresent(sql, command, "u.status = @status", "@status", status);
        SqlFilter.AddIfPresent(sql, command, "(u.full_name LIKE @like OR u.email LIKE @like OR u.phone LIKE @like)",
            "@like", text is null ? null : SqlText.Contains(text));
        return sql.ToString();
    }
}
