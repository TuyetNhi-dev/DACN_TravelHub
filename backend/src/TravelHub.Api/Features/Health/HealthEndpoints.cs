using MySqlConnector;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Data;

namespace TravelHub.Api.Features.Health;

/// <param name="Database">Only in Development (the restore guide checks it); elsewhere the name is not disclosed.
/// </param>
public sealed record DatabaseHealthDto(string Status, string? Database);

public static class HealthEndpoints
{
    public static void MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/health/database", async (MySqlConnectionFactory connections, IHostEnvironment env,
            CancellationToken ct) =>
        {
            await using var connection = await connections.OpenAsync(ct);
            await using var command = new MySqlCommand("SELECT DATABASE()", connection);
            var database = await command.ExecuteScalarAsync(ct) as string
                ?? throw new ApiException(StatusCodes.Status503ServiceUnavailable, "Chưa chọn database.");
            return Results.Ok(Report(database, env.IsDevelopment()));
        }).WithTags("Health");
    }

    public static DatabaseHealthDto Report(string database, bool isDevelopment) =>
        new("ok", isDevelopment ? database : null);
}
