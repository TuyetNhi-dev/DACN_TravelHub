using MySqlConnector;
using TravelHub.Api.Data;

namespace TravelHub.Api.Features.Weather;

/// <summary>A published tour's destination; coordinates are null until seeds/011 (or staff) fill them.</summary>
public sealed record TourDestinationRow(string Name, decimal? Latitude, decimal? Longitude)
{
    public WeatherPlace? Place => Latitude is { } lat && Longitude is { } lon ? new WeatherPlace(Name, lat, lon) : null;
}

public sealed class WeatherRepository(MySqlConnectionFactory connections)
{
    public async Task<TourDestinationRow?> FindTourDestinationAsync(ulong tourId, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT l.name, l.latitude, l.longitude
            FROM tours t JOIN locations l ON l.id = t.destination_id
            WHERE t.id = @id AND t.status = 'published'
            """, connection);
        command.Parameters.AddWithValue("@id", tourId);
        return await command.ReadSingleAsync(reader => new TourDestinationRow(reader.GetString("name"),
            reader.GetNullableDecimal("latitude"), reader.GetNullableDecimal("longitude")), ct);
    }

    /// <summary>
    /// A city with coordinates whose name matches like the tour search (accents, "đ" and spaces ignored), names
    /// starting with the text first. Null when none matches or the match has no coordinates.
    /// </summary>
    public async Task<WeatherPlace?> FindPlaceAsync(string text, CancellationToken ct)
    {
        var normalized = text.ToLowerInvariant().Replace('đ', 'd');
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT name, latitude, longitude FROM locations
            WHERE location_type = 'city' AND latitude IS NOT NULL AND longitude IS NOT NULL
              AND REPLACE(REPLACE(LOWER(name), 'đ', 'd'), ' ', '') COLLATE utf8mb4_0900_ai_ci LIKE @text
            ORDER BY REPLACE(LOWER(name), 'đ', 'd') COLLATE utf8mb4_0900_ai_ci LIKE @prefix DESC, name
            LIMIT 1
            """, connection);
        command.Parameters.AddWithValue("@text", SqlText.ContainsIgnoringSpaces(normalized));
        command.Parameters.AddWithValue("@prefix", SqlText.StartsWith(normalized));
        return await command.ReadSingleAsync(reader => new WeatherPlace(reader.GetString("name"),
            reader.GetDecimal("latitude"), reader.GetDecimal("longitude")), ct);
    }
}
