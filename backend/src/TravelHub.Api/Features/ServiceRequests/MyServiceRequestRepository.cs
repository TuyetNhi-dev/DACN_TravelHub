using System.Text.Json;
using MySqlConnector;
using TravelHub.Api.Data;

namespace TravelHub.Api.Features.ServiceRequests;

/// <summary>
/// "Yêu cầu của tôi": every query is filtered by the owner (service_requests.user_id), so another customer's
/// request reads as not found. Selects only customer-visible columns: no notes, assignee or staff names.
/// </summary>
public sealed class MyServiceRequestRepository(MySqlConnectionFactory connections)
{
    private const string SummarySelect = """
        SELECT r.id, r.request_code, r.service_type, r.status, r.created_at,
            (SELECT COUNT(*) FROM service_request_messages m WHERE m.service_request_id = r.id
                AND m.sender = 'staff' AND m.read_at IS NULL) AS unread,
            (SELECT MAX(m.created_at) FROM service_request_messages m WHERE m.service_request_id = r.id) AS last_at
        FROM service_requests r
        WHERE r.user_id = @user
        """;

    public async Task<IReadOnlyList<MyServiceRequestSummaryDto>> ListAsync(ulong userId, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand(SummarySelect + " ORDER BY r.created_at DESC, r.id DESC",
            connection);
        command.Parameters.AddWithValue("@user", userId);
        return await command.ReadAllAsync(ReadSummary, ct);
    }

    /// <summary>Requests with a staff reply the customer has not opened yet (red dot in the account menu).</summary>
    public async Task<int> CountUnreadAsync(ulong userId, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT COUNT(DISTINCT r.id) FROM service_requests r
            JOIN service_request_messages m ON m.service_request_id = r.id
            WHERE r.user_id = @user AND m.sender = 'staff' AND m.read_at IS NULL
            """, connection);
        command.Parameters.AddWithValue("@user", userId);
        return Convert.ToInt32(await command.ExecuteScalarAsync(ct));
    }

    public async Task<MyServiceRequestDetailDto?> FindAsync(ulong id, ulong userId, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand(SummarySelect.Replace("SELECT r.id,",
            "SELECT r.customer_note, r.details, r.id,") + " AND r.id = @id", connection);
        command.Parameters.AddWithValue("@user", userId);
        command.Parameters.AddWithValue("@id", id);
        var head = await command.ReadSingleAsync(reader => new
        {
            Summary = ReadSummary(reader),
            Note = reader.GetNullableString("customer_note"),
            Details = reader.GetString("details"),
        }, ct);
        if (head is null) return null;
        var messages = await ServiceRequestMessageRepository.ListAsync(connection, id, ct);
        using var details = JsonDocument.Parse(head.Details);
        return new MyServiceRequestDetailDto(head.Summary, head.Note, details.RootElement.Clone(),
            messages.Select(m => new MyServiceRequestMessageDto(m.Id, m.Sender, m.Body, m.CreatedAt)).ToList());
    }

    private static MyServiceRequestSummaryDto ReadSummary(MySqlDataReader reader) => new(
        reader.GetId("id"),
        reader.GetString("request_code"),
        reader.GetString("service_type"),
        reader.GetString("status"),
        reader.GetUtcDateTime("created_at"),
        reader.GetInt32("unread"),
        reader.GetNullableUtcDateTime("last_at"));
}
