using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Audit;

namespace TravelHub.Api.Features.Admin.Hotels;

/// <summary>
/// Writes of the hotel editor. Every method runs in one transaction with its audit row, so a failed change leaves
/// neither data nor log behind.
/// </summary>
public sealed class AdminHotelWriter(MySqlConnectionFactory connections)
{
    /// <summary>Each hotel gets its own partner row, as in seeds/002: the partner is the hotel's contract.</summary>
    public Task<ulong> InsertHotelAsync(ValidHotel hotel, Func<ulong, AuditEntry> audit, CancellationToken ct) =>
        connections.InTransactionAsync(async tx =>
        {
            var partner = await tx.InsertAsync(
                "INSERT INTO partners (partner_type, name, status) VALUES ('hotel', @name, 'active')", ct,
                ("@name", hotel.Name));
            var id = await tx.InsertAsync("""
                INSERT INTO hotels (partner_id, name, location_id, address, description, star_rating, status)
                VALUES (@partner, @name, @location, @address, @description, @stars, @status)
                """, ct, [("@partner", partner), .. HotelValues(hotel)]);
            await AuditLogWriter.WriteAsync(tx.Connection, tx.Inner, audit(id), ct);
            return id;
        }, ct);

    public Task<bool> UpdateHotelAsync(ulong id, ValidHotel hotel, AuditEntry audit, CancellationToken ct) =>
        WriteRowAsync("""
            UPDATE hotels SET name = @name, location_id = @location, address = @address,
                description = @description, star_rating = @stars, status = @status
            WHERE id = @id
            """, [("@id", id), .. HotelValues(hotel)], audit, ct);

    public Task<ulong> InsertRoomTypeAsync(ulong hotelId, ValidRoomType room, Func<ulong, AuditEntry> audit,
        CancellationToken ct) =>
        connections.InTransactionAsync(async tx =>
        {
            var id = await tx.InsertAsync("""
                INSERT INTO room_types (hotel_id, name, max_guests, description)
                VALUES (@hotel, @name, @guests, @description)
                """, ct, [("@hotel", hotelId), .. RoomValues(room)]);
            await AuditLogWriter.WriteAsync(tx.Connection, tx.Inner, audit(id), ct);
            return id;
        }, ct);

    public Task<bool> UpdateRoomTypeAsync(ulong hotelId, ulong roomTypeId, ValidRoomType room, AuditEntry audit,
        CancellationToken ct) =>
        WriteRowAsync("""
            UPDATE room_types SET name = @name, max_guests = @guests, description = @description
            WHERE id = @id AND hotel_id = @hotel
            """, [("@id", roomTypeId), ("@hotel", hotelId), .. RoomValues(room)], audit, ct);

    /// <summary>
    /// Inserts (no <paramref name="offerId"/>) or updates an offer of a room type of the hotel. The room type row is
    /// locked first, so two staff saving ranges of the same room at once are checked one after the other.
    /// <paramref name="checkRanges"/> sees the room's other enabled ranges and throws to refuse.
    /// Null when the room type or the offer is not part of this hotel.
    /// </summary>
    public Task<ulong?> SaveOfferAsync(ulong hotelId, ulong roomTypeId, ulong? offerId, ValidHotelOffer offer,
        Action<IReadOnlyList<OfferRange>> checkRanges, Func<ulong, AuditEntry> audit, CancellationToken ct) =>
        connections.InTransactionAsync<ulong?>(async tx =>
        {
            await using (var lockRoom = tx.Command(
                "SELECT id FROM room_types WHERE id = @room AND hotel_id = @hotel FOR UPDATE",
                ("@room", roomTypeId), ("@hotel", hotelId)))
            {
                if (await lockRoom.ExecuteScalarAsync(ct) is null) return null;
            }
            if (offer.Status != HotelOfferStatus.Disabled) checkRanges(await EnabledRangesAsync(tx, roomTypeId, ct));
            var id = offerId ?? 0;
            if (offerId is null)
                id = await tx.InsertAsync($"INSERT INTO hotel_offers ({OfferColumns}) VALUES ({OfferParameters})",
                    ct, [("@room", roomTypeId), .. OfferValues(offer)]);
            else if (await tx.ExecuteAsync("""
                UPDATE hotel_offers SET valid_from = @from, valid_to = @to, nightly_price = @price, terms = @terms,
                    is_non_refundable = @nonRefundable, status = @status
                WHERE id = @id AND room_type_id = @room
                """, ct, [("@id", id), ("@room", roomTypeId), .. OfferValues(offer)]) == 0)
                return null;
            await AuditLogWriter.WriteAsync(tx.Connection, tx.Inner, audit(id), ct);
            return id;
        }, ct);

    private const string OfferColumns =
        "room_type_id, valid_from, valid_to, nightly_price, currency, terms, is_non_refundable, status";
    private const string OfferParameters = "@room, @from, @to, @price, 'VND', @terms, @nonRefundable, @status";

    private static async Task<IReadOnlyList<OfferRange>> EnabledRangesAsync(Transaction tx, ulong roomTypeId,
        CancellationToken ct)
    {
        await using var command = tx.Command(
            "SELECT id, valid_from, valid_to FROM hotel_offers WHERE room_type_id = @room AND status <> 'disabled'",
            ("@room", roomTypeId));
        return await command.ReadAllAsync(r => new OfferRange(r.GetUInt64("id"), r.GetDateOnly("valid_from"),
            r.GetDateOnly("valid_to")), ct);
    }

    private Task<bool> WriteRowAsync(string sql, (string, object?)[] values, AuditEntry audit, CancellationToken ct) =>
        connections.InTransactionAsync(async tx =>
        {
            var rows = await tx.ExecuteAsync(sql, ct, values);
            if (rows > 0) await AuditLogWriter.WriteAsync(tx.Connection, tx.Inner, audit, ct);
            return rows > 0;
        }, ct);

    private static (string, object?)[] HotelValues(ValidHotel hotel) =>
    [
        ("@name", hotel.Name), ("@location", hotel.LocationId), ("@address", hotel.Address),
        ("@description", hotel.Description), ("@stars", hotel.StarRating), ("@status", hotel.Status),
    ];

    private static (string, object?)[] RoomValues(ValidRoomType room) =>
        [("@name", room.Name), ("@guests", room.MaxGuests), ("@description", room.Description)];

    private static (string, object?)[] OfferValues(ValidHotelOffer offer) =>
    [
        ("@from", offer.ValidFrom), ("@to", offer.ValidTo), ("@price", offer.NightlyPrice), ("@terms", offer.Terms),
        ("@nonRefundable", offer.IsNonRefundable), ("@status", offer.Status),
    ];
}
