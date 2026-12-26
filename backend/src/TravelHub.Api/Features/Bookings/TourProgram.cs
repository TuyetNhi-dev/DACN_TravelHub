using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Bookings;

/// <summary>
/// Itinerary and "bao gồm / không bao gồm" of a tour as the customer agreed to them: copied into the order's snapshot
/// when it is placed (plan-biz-6, 6a), so later edits to the tour never change an order.
/// </summary>
public sealed record TourProgram(IReadOnlyList<ItineraryDayDto> Itinerary, IReadOnlyList<string> Included,
    IReadOnlyList<string> Excluded);

/// <param name="IsCurrent">True for an order placed before the program was saved: this is the tour's program
/// today ("Chương trình hiện hành"), which may differ from what was sold.</param>
public sealed record TourProgramDto(IReadOnlyList<ItineraryDayDto> Itinerary, IReadOnlyList<string> Included,
    IReadOnlyList<string> Excluded, bool IsCurrent)
{
    /// <summary>The saved program wins; otherwise the current one, marked as such; null when there is neither.</summary>
    public static TourProgramDto? For(TourProgram? saved, TourProgram? current) =>
        saved is not null ? new(saved.Itinerary, saved.Included, saved.Excluded, false)
        : current is not null ? new(current.Itinerary, current.Included, current.Excluded, true)
        : null;
}

/// <summary>Reads a tour's program; used inside the booking transaction and for orders placed before 6a.</summary>
public static class TourProgramSql
{
    public static async Task<TourProgram> ReadAsync(MySqlConnection connection, MySqlTransaction? transaction,
        ulong tourId, CancellationToken ct)
    {
        await using var days = new MySqlCommand("""
            SELECT day_number, title, description FROM tour_itinerary_days WHERE tour_id = @id ORDER BY day_number
            """, connection, transaction);
        days.Parameters.AddWithValue("@id", tourId);
        var itinerary = await days.ReadAllAsync(r => new ItineraryDayDto(r.GetInt32("day_number"),
            r.GetString("title"), r.GetNullableString("description")), ct);
        await using var lines = new MySqlCommand(
            "SELECT description, is_included FROM tour_inclusions WHERE tour_id = @id ORDER BY id",
            connection, transaction);
        lines.Parameters.AddWithValue("@id", tourId);
        var inclusions = await lines.ReadAllAsync(r => new TourInclusionRow(r.GetString("description"),
            r.GetBoolean("is_included")), ct);
        var shown = TourService.ToInclusions(inclusions);
        return new TourProgram(itinerary, shown.Included, shown.Excluded);
    }
}
