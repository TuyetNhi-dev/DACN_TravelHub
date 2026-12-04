using System.Text;
using MySqlConnector;
using TravelHub.Api.Data;

namespace TravelHub.Api.Features.Admin.FlightDeals;

/// <summary>Reads of the deal editor. Writes live in <see cref="AdminFlightDealWriter"/>.</summary>
public sealed class AdminFlightDealRepository(MySqlConnectionFactory connections)
{
    private const string Select = """
        SELECT o.id, a.name AS airline, f.flight_number, lo.code AS origin_code, lo.name AS origin_name,
            ld.code AS destination_code, ld.name AS destination_name, f.depart_at, f.arrive_at, o.cabin_class,
            o.quoted_price, o.allotment_seats, o.sold_seats, o.is_featured, o.status
        FROM flight_offers o
        JOIN flights f ON f.id = o.flight_id
        JOIN airlines a ON a.id = f.airline_id
        JOIN locations lo ON lo.id = f.origin_location_id
        JOIN locations ld ON ld.id = f.destination_location_id
        """;

    /// <summary>Quotes of flights that have not left yet, soonest first.</summary>
    public async Task<(IReadOnlyList<AdminFlightOfferDto> Rows, int Total)> ListAsync(FlightOfferFilter filter,
        DateTime nowUtc, int offset, int limit, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var count = new MySqlCommand { Connection = connection };
        count.CommandText = "SELECT COUNT(*) FROM flight_offers o JOIN flights f ON f.id = o.flight_id"
            + Where(filter, nowUtc, count);
        var total = Convert.ToInt32(await count.ExecuteScalarAsync(ct));
        await using var command = new MySqlCommand { Connection = connection };
        command.CommandText = Select + Where(filter, nowUtc, command)
            + " ORDER BY f.depart_at, o.id LIMIT @limit OFFSET @offset";
        command.Parameters.AddWithValue("@limit", limit);
        command.Parameters.AddWithValue("@offset", offset);
        return (await command.ReadAllAsync(Read, ct), total);
    }

    public async Task<AdminFlightOfferDto?> FindAsync(ulong id, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand(Select + " WHERE o.id = @id", connection);
        command.Parameters.AddWithValue("@id", id);
        return await command.ReadSingleAsync(Read, ct);
    }

    private static string Where(FlightOfferFilter filter, DateTime nowUtc, MySqlCommand command)
    {
        var sql = new StringBuilder(" WHERE f.depart_at > @now");
        command.Parameters.AddWithValue("@now", nowUtc);
        SqlFilter.AddIfPresent(sql, command, "f.origin_location_id = @origin", "@origin", filter.OriginId);
        SqlFilter.AddIfPresent(sql, command, "f.destination_location_id = @destination", "@destination",
            filter.DestinationId);
        SqlFilter.AddIfPresent(sql, command, "f.depart_at >= @from", "@from", filter.DepartFromUtc);
        SqlFilter.AddIfPresent(sql, command, "f.depart_at < @before", "@before", filter.DepartBeforeUtc);
        SqlFilter.AddIfPresent(sql, command, "o.cabin_class = @cabin", "@cabin", filter.Cabin);
        if (filter.Kind == FlightOfferKind.Deal) sql.Append(" AND o.allotment_seats IS NOT NULL");
        if (filter.Kind == FlightOfferKind.Quote) sql.Append(" AND o.allotment_seats IS NULL");
        return sql.ToString();
    }

    private static AdminFlightOfferDto Read(MySqlDataReader r) => new(r.GetId("id"), r.GetString("airline"),
        r.GetString("flight_number"), r.GetString("origin_code"), r.GetString("origin_name"),
        r.GetString("destination_code"), r.GetString("destination_name"), r.GetUtcDateTime("depart_at"),
        r.GetUtcDateTime("arrive_at"), r.GetString("cabin_class"), r.GetDecimal("quoted_price"),
        r.GetNullableInt("allotment_seats"), r.GetInt32("sold_seats"), r.GetBoolean("is_featured"),
        r.GetString("status"), false);
}
