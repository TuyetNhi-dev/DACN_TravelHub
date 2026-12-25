using MySqlConnector;
using TravelHub.Api.Data;

namespace TravelHub.Api.Features.Recommendations;

/// <summary>Reads what TourRecommendationRules compares; the catalogue is small (about 130 tours).</summary>
public sealed class TourRecommendationRepository(MySqlConnectionFactory connections)
{
    private const string ToursSql = """
        SELECT t.id, t.destination_id, destination.name AS destination, t.category_id, c.name AS category,
            t.duration_days
        FROM tours t
        JOIN locations destination ON destination.id = t.destination_id
        LEFT JOIN tour_categories c ON c.id = t.category_id
        WHERE t.status = 'published'
        """;

    private const string CollectionsSql = """
        SELECT i.tour_id, c.name
        FROM tour_collection_items i
        JOIN tour_collections c ON c.id = i.collection_id
        WHERE c.is_active = 1
        ORDER BY c.sort_order, c.id
        """;

    // Same bookable rule as TourService.IsBookable: open, after today, seats left.
    private const string DeparturesSql = """
        SELECT d.tour_id, d.departure_date, d.departure_location_id, l.name AS city
        FROM tour_departures d
        JOIN locations l ON l.id = d.departure_location_id
        WHERE d.status IN ('open', 'guaranteed') AND d.departure_date > @today AND d.reserved_seats < d.capacity
        ORDER BY d.departure_date, d.id
        """;

    /// <summary>Every published tour with its active collections and bookable departures (soonest first).</summary>
    public async Task<IReadOnlyList<TourProfile>> ListProfilesAsync(DateOnly today, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        var collections = (await ReadAsync(connection, CollectionsSql, null, reader =>
                (TourId: reader.GetUInt64("tour_id"), Name: reader.GetString("name")), ct))
            .ToLookup(row => row.TourId, row => row.Name);
        var departures = (await ReadAsync(connection, DeparturesSql, today, reader => (
                TourId: reader.GetUInt64("tour_id"),
                Departure: new BookableDeparture(reader.GetDateOnly("departure_date"),
                    reader.GetUInt64("departure_location_id"), reader.GetString("city"))), ct))
            .ToLookup(row => row.TourId, row => row.Departure);
        return await ReadAsync(connection, ToursSql, null, reader =>
        {
            var id = reader.GetUInt64("id");
            return new TourProfile(id, reader.GetUInt64("destination_id"), reader.GetString("destination"),
                reader.IsDBNull(reader.GetOrdinal("category_id")) ? null : reader.GetUInt64("category_id"),
                reader.GetNullableString("category"), reader.GetInt32("duration_days"),
                collections[id].ToList(), departures[id].ToList());
        }, ct);
    }

    private static async Task<List<T>> ReadAsync<T>(MySqlConnection connection, string sql, DateOnly? today,
        Func<MySqlDataReader, T> map, CancellationToken ct)
    {
        await using var command = new MySqlCommand(sql, connection);
        if (today is { } day) command.Parameters.AddWithValue("@today", day);
        return await command.ReadAllAsync(map, ct);
    }
}
