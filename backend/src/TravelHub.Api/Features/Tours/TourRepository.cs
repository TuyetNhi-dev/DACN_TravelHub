using System.Text;
using MySqlConnector;
using TravelHub.Api.Data;

namespace TravelHub.Api.Features.Tours;

public sealed class TourRepository(MySqlConnectionFactory connections)
{
    private const string SummarySelect = """
        SELECT t.id, t.code, t.title, destination.name AS destination,
            (SELECT GROUP_CONCAT(DISTINCT l.name ORDER BY l.name SEPARATOR ', ')
             FROM tour_departures d JOIN locations l ON l.id = d.departure_location_id
             WHERE d.tour_id = t.id) AS departure_from,
            t.duration_days, t.duration_nights,
            (SELECT GROUP_CONCAT(tt.name ORDER BY tt.name SEPARATOR ', ')
             FROM tour_transport_types link JOIN transport_types tt ON tt.id = link.transport_type_id
             WHERE link.tour_id = t.id) AS transport,
            t.base_price, t.description,
            (SELECT GROUP_CONCAT(d.departure_date ORDER BY d.departure_date SEPARATOR ',')
             FROM tour_departures d
             WHERE d.tour_id = t.id AND d.status IN ('open', 'guaranteed') AND d.departure_date > @today
               AND d.reserved_seats < d.capacity) AS upcoming_dates,
            (SELECT GROUP_CONCAT(DISTINCT r.code ORDER BY r.code SEPARATOR ',')
             FROM tour_departures d
             JOIN branches b ON b.id = d.operating_branch_id
             JOIN regions r ON r.id = b.region_id
             WHERE d.tour_id = t.id AND d.status IN ('open', 'guaranteed')
                 AND d.departure_date > @today) AS departure_regions
        FROM tours t
        JOIN locations destination ON destination.id = t.destination_id
        WHERE t.status = 'published'
        """;

    /// <summary>
    /// Published tours matching <paramref name="search"/>; a null <paramref name="page"/> returns them all.
    /// </summary>
    public async Task<IReadOnlyList<TourSummaryDto>> SearchAsync(DateOnly today, TourSearch search,
        (int Offset, int Limit)? page, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        var sql = new StringBuilder(SummarySelect);
        TourSearchSql.AppendFilters(sql, command, search);
        sql.Append(TourSearchSql.OrderBy(search));
        command.Parameters.AddWithValue("@today", today);
        command.Parameters.AddWithValue("@region", search.Region);
        if (page is { } window)
        {
            sql.Append(" LIMIT @limit OFFSET @offset");
            command.Parameters.AddWithValue("@limit", window.Limit);
            command.Parameters.AddWithValue("@offset", window.Offset);
        }
        command.CommandText = sql.ToString();
        return await command.ReadAllAsync(ReadSummary, ct);
    }

    /// <summary>How many published tours match, for the "total" of a paged answer.</summary>
    public async Task<int> CountAsync(DateOnly today, TourSearch search, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        var sql = new StringBuilder("""
            SELECT COUNT(*) FROM tours t JOIN locations destination ON destination.id = t.destination_id
            WHERE t.status = 'published'
            """);
        TourSearchSql.AppendFilters(sql, command, search);
        command.Parameters.AddWithValue("@today", today);
        command.CommandText = sql.ToString();
        return Convert.ToInt32(await command.ExecuteScalarAsync(ct));
    }

    /// <summary>
    /// Per day of [from, until): how many tours have a bookable departure that day and match the other filters. The
    /// departure conditions are those of the list's date filter (TourSearchSql), so the number on a day is exactly
    /// the total the list shows once that day is chosen.
    /// </summary>
    public async Task<IReadOnlyList<TourDayCountDto>> CountByDepartureDayAsync(DateOnly today, TourSearch search,
        DateOnly from, DateOnly until, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        var sql = new StringBuilder("""
            SELECT d.departure_date, COUNT(DISTINCT t.id) AS tour_count
            FROM tours t JOIN locations destination ON destination.id = t.destination_id
            JOIN tour_departures d ON d.tour_id = t.id
            WHERE t.status = 'published' AND d.status IN ('open', 'guaranteed') AND d.departure_date > @today
              AND d.reserved_seats < d.capacity AND d.departure_date >= @from AND d.departure_date < @until
            """);
        TourSearchSql.AppendFilters(sql, command, search);
        sql.Append(" GROUP BY d.departure_date ORDER BY d.departure_date");
        command.Parameters.AddWithValue("@today", today);
        command.Parameters.AddWithValue("@from", from);
        command.Parameters.AddWithValue("@until", until);
        command.CommandText = sql.ToString();
        return await command.ReadAllAsync(reader => new TourDayCountDto(reader.GetDateOnly("departure_date"),
            reader.GetInt32("tour_count")), ct);
    }

    /// <summary>Destinations with at least one published tour, for the destination filter of /tours.</summary>
    public async Task<IReadOnlyList<TourDestinationDto>> ListDestinationsAsync(CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT l.id, l.name, COUNT(*) AS tour_count
            FROM tours t JOIN locations l ON l.id = t.destination_id
            WHERE t.status = 'published'
            GROUP BY l.id, l.name
            ORDER BY l.name
            """, connection);
        return await command.ReadAllAsync(reader => new TourDestinationDto(
            reader.GetId("id"), reader.GetString("name"), reader.GetInt32("tour_count")), ct);
    }

    /// <summary>Destinations with a published tour whose name contains the text (accent-free, đ = d).</summary>
    public async Task<IReadOnlyList<TourDestinationDto>> SuggestDestinationsAsync(string text, int limit,
        CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT l.id, l.name, COUNT(*) AS tour_count
            FROM tours t JOIN locations l ON l.id = t.destination_id
            WHERE t.status = 'published'
              AND REPLACE(REPLACE(LOWER(l.name), 'đ', 'd'), ' ', '') COLLATE utf8mb4_0900_ai_ci LIKE @text
            GROUP BY l.id, l.name
            ORDER BY REPLACE(LOWER(l.name), 'đ', 'd') COLLATE utf8mb4_0900_ai_ci LIKE @prefix DESC, l.name
            LIMIT @limit
            """, connection);
        command.Parameters.AddWithValue("@text", SqlText.ContainsIgnoringSpaces(text));
        command.Parameters.AddWithValue("@prefix", SqlText.StartsWith(text));
        command.Parameters.AddWithValue("@limit", limit);
        return await command.ReadAllAsync(reader => new TourDestinationDto(
            reader.GetId("id"), reader.GetString("name"), reader.GetInt32("tour_count")), ct);
    }

    /// <summary>
    /// Published tours matching the text like the list search (title, code, destination); titles that start with
    /// the text come first, so "ha" offers "Hà Giang…" before "Vịnh Hạ Long".
    /// </summary>
    public async Task<IReadOnlyList<TourSuggestionDto>> SuggestToursAsync(string text, int limit,
        CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand($"""
            SELECT t.id, t.code, t.title, destination.name AS destination, t.base_price
            FROM tours t JOIN locations destination ON destination.id = t.destination_id
            WHERE t.status = 'published' AND {TourSearchSql.TextMatch}
            ORDER BY REPLACE(LOWER(t.title), 'đ', 'd') COLLATE utf8mb4_0900_ai_ci LIKE @prefix DESC, t.id
            LIMIT @limit
            """, connection);
        command.Parameters.AddWithValue("@text", SqlText.ContainsIgnoringSpaces(text));
        command.Parameters.AddWithValue("@prefix", SqlText.StartsWith(text));
        command.Parameters.AddWithValue("@limit", limit);
        return await command.ReadAllAsync(reader => new TourSuggestionDto(reader.GetId("id"),
            reader.GetString("code"), reader.GetString("title"), reader.GetString("destination"),
            reader.GetDecimal("base_price")), ct);
    }

    /// <summary>Every location some departure leaves from (a few dozen rows), for the "Khởi hành từ" filter.</summary>
    public async Task<IReadOnlyList<(ulong Id, string Name)>> ListDepartureLocationsAsync(CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT DISTINCT l.id, l.name
            FROM tour_departures d JOIN locations l ON l.id = d.departure_location_id
            """, connection);
        return await command.ReadAllAsync(reader => (reader.GetUInt64("id"), reader.GetString("name")), ct);
    }

    /// <summary>Published tours of one collection, in the collection's own order.</summary>
    public async Task<IReadOnlyList<TourSummaryDto>> ListByCollectionAsync(ulong collectionId, DateOnly today,
        CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand(SummarySelect + """
             AND EXISTS (SELECT 1 FROM tour_collection_items i WHERE i.tour_id = t.id AND i.collection_id = @collection)
            ORDER BY (SELECT i.sort_order FROM tour_collection_items i
                      WHERE i.tour_id = t.id AND i.collection_id = @collection), t.id
            """, connection);
        command.Parameters.AddWithValue("@today", today);
        command.Parameters.AddWithValue("@collection", collectionId);
        return await command.ReadAllAsync(ReadSummary, ct);
    }

    public async Task<TourSummaryDto?> FindPublishedAsync(ulong id, DateOnly today, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand(SummarySelect + " AND t.id = @id", connection);
        command.Parameters.AddWithValue("@today", today);
        command.Parameters.AddWithValue("@id", id);
        return await command.ReadSingleAsync(ReadSummary, ct);
    }

    /// <summary>Published tours among <paramref name="ids"/>, unordered (the caller orders them).</summary>
    public async Task<IReadOnlyList<TourSummaryDto>> ListPublishedByIdsAsync(IReadOnlyList<ulong> ids, DateOnly today,
        CancellationToken ct)
    {
        if (ids.Count == 0) return [];
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        var names = ids.Select((_, i) => "@tour" + i).ToList();
        command.CommandText = SummarySelect + " AND t.id IN (" + string.Join(", ", names) + ")";
        for (var i = 0; i < ids.Count; i++) command.Parameters.AddWithValue(names[i], ids[i]);
        command.Parameters.AddWithValue("@today", today);
        return await command.ReadAllAsync(ReadSummary, ct);
    }

    public async Task<IReadOnlyList<ItineraryDayDto>> ListItineraryAsync(ulong tourId, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT day_number, title, description FROM tour_itinerary_days
            WHERE tour_id = @id ORDER BY day_number
            """, connection);
        command.Parameters.AddWithValue("@id", tourId);
        return await command.ReadAllAsync(reader => new ItineraryDayDto(
            reader.GetInt32("day_number"), reader.GetString("title"), reader.GetNullableString("description")), ct);
    }

    /// <summary>Photos, cover (lowest sort_order) first; id breaks ties so the order never changes between calls.</summary>
    public async Task<IReadOnlyList<TourImageRow>> ListImagesAsync(ulong tourId, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT image_url, alt_text, sort_order FROM tour_images
            WHERE tour_id = @id ORDER BY sort_order, id
            """, connection);
        command.Parameters.AddWithValue("@id", tourId);
        return await command.ReadAllAsync(reader => new TourImageRow(
            reader.GetString("image_url"), reader.GetNullableString("alt_text"), reader.GetInt32("sort_order")), ct);
    }

    /// <summary>Inclusion lines in insertion order, which is the order the operator wrote them in.</summary>
    public async Task<IReadOnlyList<TourInclusionRow>> ListInclusionsAsync(ulong tourId, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT description, is_included FROM tour_inclusions
            WHERE tour_id = @id ORDER BY id
            """, connection);
        command.Parameters.AddWithValue("@id", tourId);
        return await command.ReadAllAsync(reader => new TourInclusionRow(
            reader.GetString("description"), reader.GetBoolean("is_included")), ct);
    }

    /// <summary>
    /// Open departures of published tours after today with at least <paramref name="seats"/> seats left (the
    /// <see cref="TourService.IsBookable"/> rule), for the budget search; the remaining checks are TourBudgetRules.
    /// <paramref name="text"/> narrows to a destination or tour name with the public search's match.
    /// </summary>
    public async Task<IReadOnlyList<BudgetDepartureRow>> ListBudgetDeparturesAsync(DateOnly today, int seats,
        string? text, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        var sql = new StringBuilder("""
            SELECT d.tour_id, d.id, d.departure_date, l.name AS city, d.capacity - d.reserved_seats AS seats_left,
                t.duration_days, d.adult_price, d.child_price, d.infant_price
            FROM tour_departures d
            JOIN tours t ON t.id = d.tour_id
            JOIN locations destination ON destination.id = t.destination_id
            JOIN locations l ON l.id = d.departure_location_id
            WHERE t.status = 'published' AND d.status IN ('open', 'guaranteed') AND d.departure_date > @today
              AND d.capacity - d.reserved_seats >= @seats
            """);
        SqlFilter.AddIfPresent(sql, command, TourSearchSql.TextMatch, "@text",
            text is null ? null : SqlText.ContainsIgnoringSpaces(text));
        command.CommandText = sql.Append(" ORDER BY d.departure_date, d.id").ToString();
        command.Parameters.AddWithValue("@today", today);
        command.Parameters.AddWithValue("@seats", seats);
        return await command.ReadAllAsync(reader => new BudgetDepartureRow(reader.GetUInt64("tour_id"),
            reader.GetId("id"), reader.GetDateOnly("departure_date"), reader.GetString("city"),
            reader.GetInt32("seats_left"), reader.GetInt32("duration_days"), reader.GetDecimal("adult_price"),
            reader.GetNullableDecimal("child_price"), reader.GetNullableDecimal("infant_price")), ct);
    }

    /// <summary>
    /// Seats left on the bookable departures (same rule as <see cref="TourService.IsBookable"/>) of the given tours,
    /// soonest first: the assistant's tour cards show the seats of the date they display.
    /// </summary>
    public async Task<IReadOnlyList<DepartureSeatsRow>> ListBookableSeatsAsync(IReadOnlyList<ulong> tourIds,
        DateOnly today, CancellationToken ct)
    {
        if (tourIds.Count == 0) return [];
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        var names = tourIds.Select((_, i) => "@tour" + i).ToList();
        command.CommandText = """
            SELECT d.tour_id, d.departure_date, d.capacity - d.reserved_seats AS seats_left
            FROM tour_departures d
            WHERE d.status IN ('open', 'guaranteed') AND d.departure_date > @today AND d.reserved_seats < d.capacity
            """ + " AND d.tour_id IN (" + string.Join(", ", names) + ") ORDER BY d.departure_date, d.id";
        for (var i = 0; i < tourIds.Count; i++) command.Parameters.AddWithValue(names[i], tourIds[i]);
        command.Parameters.AddWithValue("@today", today);
        return await command.ReadAllAsync(reader => new DepartureSeatsRow(
            reader.GetId("tour_id"), reader.GetDateOnly("departure_date"), reader.GetInt32("seats_left")), ct);
    }

    /// <summary>Departures from today on, excluding cancelled ones, which customers never need to see.</summary>
    public async Task<IReadOnlyList<TourDepartureRow>> ListUpcomingDeparturesAsync(
        ulong tourId, DateOnly today, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT d.id, l.name AS departure_from, l.latitude, l.longitude, d.departure_date, d.return_date,
                d.capacity, d.reserved_seats, d.adult_price, d.child_price, d.infant_price, d.is_non_refundable,
                d.status, d.min_guests
            FROM tour_departures d JOIN locations l ON l.id = d.departure_location_id
            WHERE d.tour_id = @id AND d.departure_date >= @today AND d.status <> 'cancelled'
            ORDER BY d.departure_date, d.id
            """, connection);
        command.Parameters.AddWithValue("@id", tourId);
        command.Parameters.AddWithValue("@today", today);
        return await command.ReadAllAsync(ReadDeparture, ct);
    }

    /// <summary>
    /// Departures of published tours leaving after today and up to <paramref name="until"/>, soonest first. The
    /// filter is the same bookable rule as <see cref="TourService.IsBookable"/>: open, in the future, seats left.
    /// </summary>
    public async Task<IReadOnlyList<UpcomingDepartureRow>> ListDepartingSoonAsync(
        DateOnly today, DateOnly until, int limit, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT d.id AS departure_id, t.id AS tour_id, t.code, t.title, destination.name AS destination,
                origin.name AS departure_from, d.departure_date, t.duration_days, t.duration_nights,
                d.capacity, d.reserved_seats, d.adult_price
            FROM tour_departures d
            JOIN tours t ON t.id = d.tour_id
            JOIN locations destination ON destination.id = t.destination_id
            JOIN locations origin ON origin.id = d.departure_location_id
            WHERE t.status = 'published' AND d.status IN ('open', 'guaranteed')
              AND d.departure_date > @today AND d.departure_date <= @until
              AND d.reserved_seats < d.capacity
            ORDER BY d.departure_date, d.id
            LIMIT @limit
            """, connection);
        command.Parameters.AddWithValue("@today", today);
        command.Parameters.AddWithValue("@until", until);
        command.Parameters.AddWithValue("@limit", limit);
        return await command.ReadAllAsync(ReadDepartingSoon, ct);
    }

    private static UpcomingDepartureRow ReadDepartingSoon(MySqlDataReader reader) => new(
        reader.GetId("departure_id"),
        reader.GetId("tour_id"),
        reader.GetString("code"),
        reader.GetString("title"),
        reader.GetString("destination"),
        reader.GetString("departure_from"),
        reader.GetDateOnly("departure_date"),
        reader.GetInt32("duration_days"),
        reader.GetInt32("duration_nights"),
        reader.GetInt32("capacity"),
        reader.GetInt32("reserved_seats"),
        reader.GetDecimal("adult_price"));

    private static TourSummaryDto ReadSummary(MySqlDataReader reader) => new(
        reader.GetId("id"),
        reader.GetString("code"),
        reader.GetString("title"),
        reader.GetString("destination"),
        reader.GetNullableString("departure_from"),
        reader.GetInt32("duration_days"),
        reader.GetInt32("duration_nights"),
        reader.GetNullableString("transport"),
        reader.GetDecimal("base_price"),
        reader.GetNullableString("description"),
        reader.GetDateList("upcoming_dates"),
        SplitCodes(reader.GetNullableString("departure_regions")));

    private static IReadOnlyList<string> SplitCodes(string? value) =>
        string.IsNullOrEmpty(value) ? [] : value.Split(',');

    private static TourDepartureRow ReadDeparture(MySqlDataReader reader) => new(
        reader.GetId("id"),
        reader.GetString("departure_from"),
        reader.GetDateOnly("departure_date"),
        reader.GetDateOnly("return_date"),
        reader.GetInt32("capacity"),
        reader.GetInt32("reserved_seats"),
        reader.GetDecimal("adult_price"),
        reader.GetNullableDecimal("child_price"),
        reader.GetString("status"),
        reader.GetNullableDecimal("infant_price"),
        reader.GetBoolean("is_non_refundable"),
        MapPointDto.From(reader.GetString("departure_from"), reader.GetNullableDecimal("latitude"),
            reader.GetNullableDecimal("longitude")),
        reader.GetInt32("min_guests"));

    /// <summary>The tour's destination with its coordinates; null when the tour has none set.</summary>
    public async Task<MapPointDto?> FindDestinationPointAsync(ulong tourId, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT l.name, l.latitude, l.longitude
            FROM tours t JOIN locations l ON l.id = t.destination_id
            WHERE t.id = @id AND l.latitude IS NOT NULL AND l.longitude IS NOT NULL
            """, connection);
        command.Parameters.AddWithValue("@id", tourId);
        return await command.ReadSingleAsync(reader => new MapPointDto(reader.GetString("name"),
            reader.GetDecimal("latitude"), reader.GetDecimal("longitude")), ct);
    }
}
