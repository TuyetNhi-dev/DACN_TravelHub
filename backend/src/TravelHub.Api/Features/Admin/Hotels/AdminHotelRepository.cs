using System.Text;
using MySqlConnector;
using TravelHub.Api.Data;

namespace TravelHub.Api.Features.Admin.Hotels;

/// <summary>Reads of the hotel editor. Writes live in <see cref="AdminHotelWriter"/>.</summary>
public sealed class AdminHotelRepository(MySqlConnectionFactory connections)
{
    public async Task<(IReadOnlyList<AdminHotelSummaryDto> Rows, int Total)> ListAsync(string? text, string? status,
        DateOnly today, int offset, int limit, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var count = new MySqlCommand { Connection = connection };
        count.CommandText = "SELECT COUNT(*) FROM hotels h" + Where(text, status, count);
        var total = Convert.ToInt32(await count.ExecuteScalarAsync(ct));
        await using var command = new MySqlCommand { Connection = connection };
        command.CommandText = """
            SELECT h.id, h.name, l.name AS location_name, h.star_rating, h.status,
                (SELECT COUNT(*) FROM room_types r WHERE r.hotel_id = h.id) AS room_types,
                (SELECT MIN(o.nightly_price) FROM room_types r JOIN hotel_offers o ON o.room_type_id = r.id
                 WHERE r.hotel_id = h.id AND o.status = 'active' AND o.valid_to >= @today) AS lowest_price
            FROM hotels h JOIN locations l ON l.id = h.location_id
            """ + Where(text, status, command) + " ORDER BY h.name, h.id LIMIT @limit OFFSET @offset";
        command.Parameters.AddWithValue("@today", today);
        command.Parameters.AddWithValue("@limit", limit);
        command.Parameters.AddWithValue("@offset", offset);
        return (await command.ReadAllAsync(r => new AdminHotelSummaryDto(r.GetId("id"), r.GetString("name"),
            r.GetString("location_name"), r.GetNullableInt("star_rating"), r.GetString("status"),
            r.GetInt32("room_types"), r.GetNullableDecimal("lowest_price")), ct), total);
    }

    public async Task<AdminHotelDetailDto?> FindAsync(ulong id, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand("""
            SELECT id, name, location_id, address, description, star_rating, status FROM hotels WHERE id = @id
            """, connection);
        command.Parameters.AddWithValue("@id", id);
        var hotel = await command.ReadSingleAsync(r => new AdminHotelDetailDto(r.GetId("id"), r.GetString("name"),
            r.GetId("location_id"), r.GetNullableString("address"), r.GetNullableString("description"),
            r.GetNullableInt("star_rating"), r.GetString("status"), [], false), ct);
        return hotel is null ? null : hotel with { RoomTypes = await RoomTypesAsync(connection, id, ct) };
    }

    private static async Task<IReadOnlyList<AdminRoomTypeDto>> RoomTypesAsync(MySqlConnection connection,
        ulong hotelId, CancellationToken ct)
    {
        await using var offersCommand = new MySqlCommand("""
            SELECT o.id, o.room_type_id, o.valid_from, o.valid_to, o.nightly_price, o.terms, o.is_non_refundable,
                o.status
            FROM hotel_offers o JOIN room_types r ON r.id = o.room_type_id
            WHERE r.hotel_id = @id ORDER BY o.valid_from, o.id
            """, connection);
        offersCommand.Parameters.AddWithValue("@id", hotelId);
        var offers = (await offersCommand.ReadAllAsync(r => (RoomTypeId: r.GetId("room_type_id"),
            Offer: new AdminHotelOfferDto(r.GetId("id"), r.GetDateOnly("valid_from"),
                r.GetDateOnly("valid_to"), r.GetDecimal("nightly_price"),
                r.GetNullableString("terms"), r.GetBoolean("is_non_refundable"), r.GetString("status"))), ct))
            .ToLookup(row => row.RoomTypeId, row => row.Offer);
        await using var command = new MySqlCommand(
            "SELECT id, name, max_guests, description FROM room_types WHERE hotel_id = @id ORDER BY id", connection);
        command.Parameters.AddWithValue("@id", hotelId);
        return await command.ReadAllAsync(r => new AdminRoomTypeDto(r.GetId("id"), r.GetString("name"),
            r.GetInt32("max_guests"), r.GetNullableString("description"), offers[r.GetId("id")].ToList()), ct);
    }

    private static string Where(string? text, string? status, MySqlCommand command)
    {
        var sql = new StringBuilder(" WHERE 1 = 1");
        SqlFilter.AddIfPresent(sql, command, "h.status = @status", "@status", status);
        SqlFilter.AddIfPresent(sql, command, "h.name LIKE @like", "@like",
            text is null ? null : SqlText.Contains(text));
        return sql.ToString();
    }
}
