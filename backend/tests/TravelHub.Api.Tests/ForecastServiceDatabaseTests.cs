using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MySqlConnector;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Departures;
using TravelHub.Api.Features.AdminAssistant.Tools;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Forecast;
using static TravelHub.Api.Tests.LocalTestDatabase;

namespace TravelHub.Api.Tests;

/// <summary>
/// The forecast run on the real database: one row per departure on sale, read back on the departure list (and its
/// "at risk" filter), by the assistant tool within the session scope only, and on the detail, 404 outside the view.
/// Deletes every forecast row and audit row it wrote. Opt-in (<see cref="LocalTestDatabase"/>); needs the seed.
/// </summary>
[Collection(LocalTestDatabase.Collection)]
public sealed class ForecastServiceDatabaseTests
{
    [DatabaseFact]
    public async Task A_run_stores_one_forecast_per_departure_and_every_reader_respects_the_scope()
    {
        var connections = Connections();
        var forecastsBefore = await ScalarAsync(connections, "SELECT COALESCE(MAX(id), 0) FROM departure_forecasts");
        var auditBefore = await ScalarAsync(connections, "SELECT COALESCE(MAX(id), 0) FROM audit_logs");
        var adminId = await ScalarAsync(connections, "SELECT id FROM users WHERE email = 'quantri@saihanh.example'");
        var access = new AdminAccessService(new OrganizationRepository(connections));
        var service = Service(connections, access);
        try
        {
            var run = await service.RecomputeAsync(Admin(adminId), CancellationToken.None);
            var targets = await new ForecastRepository(connections).TargetsAsync(Clock.Today, CancellationToken.None);
            Assert.Equal(targets.Count, run.Computed);
            Assert.Equal((ulong)targets.Count, await ScalarAsync(connections,
                $"SELECT COUNT(*) FROM departure_forecasts WHERE id > {forecastsBefore}"));

            var departures = Departures(connections, access);
            var atRisk = await departures.ListAsync(Admin(adminId),
                new AdminDepartureQuery(null, null, null, null, null, 1, 100, AtRisk: true), CancellationToken.None);
            Assert.All(atRisk.Rows, d => Assert.Contains(d.Forecast!.Risk, new[] { ForecastRisk.High, ForecastRisk.Medium }));
            // From tomorrow: the demo data also holds past departures left "open", which get no forecast.
            var all = await departures.ListAsync(Admin(adminId), new AdminDepartureQuery(null, null,
                Clock.Today.AddDays(1), null, null, 1, 100), CancellationToken.None);
            Assert.Contains(all.Rows, d => d.Forecast is { Predicted: not null, TrainedOnSimulated: true });

            var sample = all.Rows.First(d => d.Forecast?.Predicted is not null && d.Status == "open");
            var branch = ulong.Parse(sample.BranchId, CultureInfo.InvariantCulture);
            var tool = new DepartureForecastsTool(new ForecastRepository(connections), Clock);
            var own = await tool.ExecuteAsync(Manager(branch), AdminToolSchemas.NoParameters, CancellationToken.None);
            var other = await tool.ExecuteAsync(Manager(branch + 1000), AdminToolSchemas.NoParameters,
                CancellationToken.None);
            Assert.Empty(other.Tasks!);
            Assert.All(own.Tasks!, t => Assert.StartsWith("/admin/departures/", t.Card.Url));

            var detail = await service.DetailAsync(Admin(adminId), sample.Id, CancellationToken.None);
            Assert.Equal(sample.Forecast!.Predicted, detail.Forecast!.Predicted);
            // A real branch other than the departure's: the session is valid, the departure is outside its view.
            var stranger = Staff(await ScalarAsync(connections, $"SELECT MIN(id) FROM branches WHERE id <> {branch}"));
            Assert.Equal(404, (await Assert.ThrowsAsync<ApiException>(() => service.DetailAsync(stranger, sample.Id,
                CancellationToken.None))).StatusCode);
        }
        finally
        {
            await ExecuteAsync(connections, $"DELETE FROM departure_forecasts WHERE id > {forecastsBefore}");
            await ExecuteAsync(connections, $"DELETE FROM audit_logs WHERE id > {auditBefore} AND action = 'forecast.recompute'");
        }
    }

    private static ForecastService Service(MySqlConnectionFactory connections, AdminAccessService access) =>
        new(new ForecastRepository(connections), new AdminDepartureRepository(connections), access,
            new DemandForecaster(new SsaSeasonalForecaster()), Options.Create(new ForecastOptions()), Clock,
            NullLogger<ForecastService>.Instance);

    private static AdminDepartureService Departures(MySqlConnectionFactory connections, AdminAccessService access)
    {
        var (repository, _, emails) = Services(connections);
        return new AdminDepartureService(access, new AdminDepartureRepository(connections),
            new DepartureCancellation(repository, emails, NullLogger<DepartureCancellation>.Instance),
            new DepartureCompletion(repository, NullLogger<DepartureCompletion>.Instance), Clock, emails);
    }

    private static AdminAccess Manager(ulong branch)
    {
        var scope = new ScopeSet(false, new HashSet<ulong> { branch });
        return new AdminAccess(2, false, scope, scope);
    }

    private static Account Admin(ulong id) => Person(id, RoleCodes.Admin, RoleScopes.Global, null);

    private static Account Staff(ulong branch) => Person(9_999_999, RoleCodes.Staff, RoleScopes.Branch, branch);

    private static Account Person(ulong id, string role, string scope, ulong? branch) => new(new AuthUserDto(
        id.ToString(CultureInfo.InvariantCulture), "Người thử", "thu@saihanh.example", null,
        [new RoleAssignmentDto(role, scope, null, branch?.ToString(CultureInfo.InvariantCulture))]), "hash", null,
        AccountStatus.Active);

    private static async Task<ulong> ScalarAsync(MySqlConnectionFactory connections, string sql)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(sql, connection);
        return Convert.ToUInt64(await command.ExecuteScalarAsync() ?? throw new InvalidOperationException("Needs the seed."));
    }

    private static async Task ExecuteAsync(MySqlConnectionFactory connections, string sql)
    {
        await using var connection = await connections.OpenAsync(CancellationToken.None);
        await using var command = new MySqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
