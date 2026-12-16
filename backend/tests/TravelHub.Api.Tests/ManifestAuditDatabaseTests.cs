using System.Globalization;
using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.Auth;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// The group list carries passengers' personal and health notes: viewing it and downloading the Excel file each
/// leave one audit row naming the departure and guest count, never the content. Deletes its own rows afterwards.
/// Real database, opt-in (see <see cref="LocalTestDatabase"/>); needs the ADMIN demo account.
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class ManifestAuditDatabaseTests
{
    private const string AdminEmail = "quantri@saihanh.example";

    [DatabaseFact]
    public async Task Viewing_and_exporting_the_group_list_each_write_one_audit_row()
    {
        var connections = Connections();
        var service = new ManifestService(new AdminAccessService(new OrganizationRepository(connections)),
            new AdminDepartureRepository(connections), new ManifestRepository(connections));
        var (adminId, departureId) = await FixtureAsync(connections);
        var admin = new Account(new AuthUserDto(adminId.ToString(CultureInfo.InvariantCulture), "Quản trị", AdminEmail,
            null, [new RoleAssignmentDto(RoleCodes.Admin, RoleScopes.Global, null, null)]), "hash", null,
            AccountStatus.Active);
        var before = await LastAuditIdAsync(connections);
        try
        {
            await service.GetAsync(admin, departureId, CancellationToken.None);
            var (content, _) = await service.ExportAsync(admin, departureId, CancellationToken.None);

            Assert.NotEmpty(content);
            var rows = await RowsSinceAsync(connections, before, departureId);
            Assert.Equal([AuditActions.ManifestView, AuditActions.ManifestExport], rows.Select(r => r.Action));
            Assert.All(rows, row => Assert.Equal(adminId, row.Actor));
            Assert.All(rows, row => Assert.Contains("danh sách đoàn", row.Summary));
        }
        finally
        {
            await ExecuteAsync(connections, "DELETE FROM audit_logs WHERE id > @before AND entity_id = @departure"
                + " AND action IN ('departure.manifest_view', 'departure.manifest_export')", before, departureId);
        }
    }

    private static async Task<(ulong Admin, string Departure)> FixtureAsync(MySqlConnectionFactory connections)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand("""
            SELECT (SELECT id FROM users WHERE email = @email),
                (SELECT id FROM tour_departures ORDER BY departure_date DESC LIMIT 1)
            """, connection);
        command.Parameters.AddWithValue("@email", AdminEmail);
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();
        if (reader.IsDBNull(0) || reader.IsDBNull(1))
            throw new InvalidOperationException($"Needs the demo seed ({AdminEmail}) and a departure.");
        return (Convert.ToUInt64(reader.GetValue(0)),
            Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture)!);
    }

    private static async Task<ulong> LastAuditIdAsync(MySqlConnectionFactory connections)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand("SELECT COALESCE(MAX(id), 0) FROM audit_logs", connection);
        return Convert.ToUInt64(await command.ExecuteScalarAsync());
    }

    private sealed record AuditRow(string Action, ulong Actor, string Summary);

    private static async Task<List<AuditRow>> RowsSinceAsync(MySqlConnectionFactory connections, ulong before,
        string departureId)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand("""
            SELECT action, actor_user_id, summary FROM audit_logs
            WHERE id > @before AND entity_type = 'departure' AND entity_id = @departure ORDER BY id
            """, connection);
        command.Parameters.AddWithValue("@before", before);
        command.Parameters.AddWithValue("@departure", departureId);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<AuditRow>();
        while (await reader.ReadAsync())
            rows.Add(new AuditRow(reader.GetString(0), Convert.ToUInt64(reader.GetValue(1)), reader.GetString(2)));
        return rows;
    }

    private static async Task ExecuteAsync(MySqlConnectionFactory connections, string sql, ulong before,
        string departureId)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(sql, connection);
        command.Parameters.AddWithValue("@before", before);
        command.Parameters.AddWithValue("@departure", departureId);
        await command.ExecuteNonQueryAsync();
    }
}
