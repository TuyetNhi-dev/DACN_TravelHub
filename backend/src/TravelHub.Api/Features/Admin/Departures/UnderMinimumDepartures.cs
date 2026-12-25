using System.Text;
using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Admin.Departures;

/// <summary>A departure leaving soon whose confirmed guests are still under its minimum.</summary>
/// <param name="ConfirmedGuests">Adults and children of confirmed or completed orders; seats still held by unpaid
/// orders are not counted, since those may yet expire.</param>
public sealed record UnderMinimumDepartureDto(string DepartureId, string TourId, string TourCode, string TourTitle,
    DateOnly DepartureDate, string BranchName, string Status, int ConfirmedGuests, int MinGuests, int Capacity);

/// <summary>"Lịch sắp đi chưa đủ khách": shown on the dashboard and the statistics page. Nothing is cancelled
/// automatically; staff decide (Đảm bảo khởi hành or Hủy lịch) on the departures page.</summary>
public static class UnderMinimumRules
{
    /// <summary>From tomorrow to today + this many days (Vietnam calendar).</summary>
    public const int Days = 7;
}

/// <summary>Departures of the given scope (operating branch) under their minimum, soonest first.</summary>
public sealed class UnderMinimumRepository(MySqlConnectionFactory connections)
{
    public const int MaxRows = 30;

    public async Task<IReadOnlyList<UnderMinimumDepartureDto>> ListAsync(ScopeSet scope, DateOnly today,
        CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        var sql = new StringBuilder("""
            SELECT d.id, d.tour_id, t.code, t.title, d.departure_date, b.name AS branch_name, d.status, d.min_guests,
                d.capacity, COALESCE(g.guests, 0) AS confirmed_guests
            FROM tour_departures d
            JOIN tours t ON t.id = d.tour_id
            JOIN branches b ON b.id = d.operating_branch_id
            LEFT JOIN (
                SELECT td.tour_departure_id, SUM(td.adult_count + td.child_count) AS guests
                FROM tour_booking_details td JOIN booking_items i ON i.id = td.booking_item_id
                WHERE i.status IN (@confirmed, @completed)
                GROUP BY td.tour_departure_id
            ) g ON g.tour_departure_id = d.id
            -- Only open or closed departures still need a decision: guaranteed ones run whatever the count.
            WHERE d.status IN (@open, @closed) AND d.departure_date > @today AND d.departure_date <= @until
                AND COALESCE(g.guests, 0) < d.min_guests
            """);
        ScopeSql.AppendBranchFilter(sql, command, "d.operating_branch_id", scope);
        command.CommandText = sql.Append(" ORDER BY d.departure_date, d.id LIMIT @limit").ToString();
        command.Parameters.AddWithValue("@confirmed", BookingItemStatus.Confirmed);
        command.Parameters.AddWithValue("@completed", BookingItemStatus.Completed);
        command.Parameters.AddWithValue("@open", DepartureStatus.Open);
        command.Parameters.AddWithValue("@closed", DepartureStatus.Closed);
        command.Parameters.AddWithValue("@today", today);
        command.Parameters.AddWithValue("@until", today.AddDays(UnderMinimumRules.Days));
        command.Parameters.AddWithValue("@limit", MaxRows);
        return await command.ReadAllAsync(r => new UnderMinimumDepartureDto(r.GetId("id"), r.GetId("tour_id"),
            r.GetString("code"), r.GetString("title"), r.GetDateOnly("departure_date"), r.GetString("branch_name"),
            r.GetString("status"), Convert.ToInt32(r.GetValue(r.GetOrdinal("confirmed_guests"))),
            r.GetInt32("min_guests"), r.GetInt32("capacity")), ct);
    }
}
