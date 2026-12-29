using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Audit;

namespace TravelHub.Api.Features.ServiceRequests;

/// <summary>Who gets the email of a staff reply. <paramref name="HasAccount"/>: the customer can reply on the site.
/// </summary>
public sealed record ReplyRecipient(string Code, string FullName, string? Email, bool HasAccount);

/// <summary>service_request_messages (migration 035): the conversation with the customer, never internal notes.</summary>
public sealed class ServiceRequestMessageRepository(MySqlConnectionFactory connections)
{
    /// <summary>Saves a staff reply and, for a request still "new", marks it contacted; the audit row commits with
    /// both. Returns the message id, or null when no request has this id.</summary>
    public Task<ulong?> AddStaffReplyAsync(ulong requestId, ulong staffId, string body, DateTime nowUtc,
        AuditEntry audit, CancellationToken ct) => connections.InTransactionAsync<ulong?>(async tx =>
        {
            var messageId = await tx.InsertAsync("""
                INSERT INTO service_request_messages (service_request_id, sender, author_user_id, body, created_at)
                SELECT id, 'staff', @author, @body, @now FROM service_requests WHERE id = @id
                """, ct, ("@id", requestId), ("@author", staffId), ("@body", body), ("@now", nowUtc));
            if (messageId == 0) return null;
            await tx.ExecuteAsync("UPDATE service_requests SET status = @contacted WHERE id = @id AND status = @new",
                ct, ("@id", requestId), ("@contacted", ServiceRequestStatus.Contacted),
                ("@new", ServiceRequestStatus.New));
            await AuditLogWriter.WriteAsync(tx.Connection, tx.Inner, audit, ct);
            return messageId;
        }, ct);

    /// <summary>Saves a customer reply to their own request; false when the request is not theirs.</summary>
    public async Task<bool> AddCustomerMessageAsync(ulong requestId, ulong userId, string body, DateTime nowUtc,
        CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            INSERT INTO service_request_messages (service_request_id, sender, author_user_id, body, created_at)
            SELECT id, 'customer', @user, @body, @now FROM service_requests WHERE id = @id AND user_id = @user
            """, connection);
        command.Parameters.AddWithValue("@id", requestId);
        command.Parameters.AddWithValue("@user", userId);
        command.Parameters.AddWithValue("@body", body);
        command.Parameters.AddWithValue("@now", nowUtc);
        return await command.ExecuteNonQueryAsync(ct) == 1;
    }

    public async Task<ReplyRecipient?> RecipientAsync(ulong requestId, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        // The address typed on the form wins; a signed-in sender who left it empty still has the account email.
        await using var command = new MySqlCommand("""
            SELECT r.request_code, r.full_name, COALESCE(r.email, u.email) AS email, r.user_id IS NOT NULL AS member
            FROM service_requests r LEFT JOIN users u ON u.id = r.user_id
            WHERE r.id = @id
            """, connection);
        command.Parameters.AddWithValue("@id", requestId);
        return await command.ReadSingleAsync(reader => new ReplyRecipient(reader.GetString("request_code"),
            reader.GetString("full_name"), reader.GetNullableString("email"), reader.GetBoolean("member")), ct);
    }

    /// <summary>Body of a staff message of this request whose email failed; null otherwise (nothing to resend).</summary>
    public async Task<string?> FailedReplyAsync(ulong requestId, ulong messageId, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT body FROM service_request_messages
            WHERE id = @message AND service_request_id = @id AND sender = 'staff' AND email_status = @failed
            """, connection);
        command.Parameters.AddWithValue("@message", messageId);
        command.Parameters.AddWithValue("@id", requestId);
        command.Parameters.AddWithValue("@failed", MessageEmailStatus.Failed);
        return await command.ExecuteScalarAsync(ct) as string;
    }

    /// <param name="audit">A resend is an admin action of its own, logged with the new status; null after a reply
    /// (already logged with the message).</param>
    public Task SetEmailStatusAsync(ulong messageId, string status, AuditEntry? audit, CancellationToken ct) =>
        connections.InTransactionAsync(async tx =>
        {
            await tx.ExecuteAsync("UPDATE service_request_messages SET email_status = @status WHERE id = @id", ct,
                ("@status", status), ("@id", messageId));
            if (audit is not null) await AuditLogWriter.WriteAsync(tx.Connection, tx.Inner, audit, ct);
            return true;
        }, ct);

    /// <summary>The reader opened the request: every unread message from <paramref name="sender"/> is now read.
    /// </summary>
    public async Task MarkReadAsync(ulong requestId, string sender, DateTime nowUtc, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            UPDATE service_request_messages SET read_at = @now
            WHERE service_request_id = @id AND sender = @sender AND read_at IS NULL
            """, connection);
        command.Parameters.AddWithValue("@now", nowUtc);
        command.Parameters.AddWithValue("@id", requestId);
        command.Parameters.AddWithValue("@sender", sender);
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>The whole conversation, oldest first.</summary>
    public static async Task<IReadOnlyList<ServiceRequestMessageDto>> ListAsync(MySqlConnection connection,
        ulong requestId, CancellationToken ct)
    {
        await using var command = new MySqlCommand("""
            SELECT m.id, m.sender, u.full_name AS author_name, m.body, m.email_status, m.read_at, m.created_at
            FROM service_request_messages m LEFT JOIN users u ON u.id = m.author_user_id
            WHERE m.service_request_id = @id
            ORDER BY m.created_at, m.id
            """, connection);
        command.Parameters.AddWithValue("@id", requestId);
        return await command.ReadAllAsync(reader => new ServiceRequestMessageDto(reader.GetId("id"),
            reader.GetString("sender"), reader.GetNullableString("author_name"), reader.GetString("body"),
            reader.GetNullableString("email_status"), reader.GetNullableUtcDateTime("read_at"),
            reader.GetUtcDateTime("created_at")), ct);
    }
}
