using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Admin.Tours;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Forecast;

/// <summary>
/// Booking curves for the forecast. Real curves come from paid tour orders: each order counts its current guests
/// (adults + children, so a partial cancellation is already deducted) from the later of its payment and its last date
/// change onto this departure, in Vietnam days before departure. Simulated curves come from
/// departure_booking_history (migration 031).
/// </summary>
public sealed partial class ForecastRepository(MySqlConnectionFactory connections)
{
    // Vietnam has no daylight saving: a fixed offset needs no time-zone tables in MySQL.
    private const string VietnamDay = "DATE(CONVERT_TZ({0}, '+00:00', '+07:00'))";

    private static readonly string PaidOrders = $"""
        SELECT d.id AS departure_id, d.tour_id, r.code AS region, t.duration_days, d.departure_date, d.capacity,
            d.min_guests, td.adult_count + td.child_count AS guests,
            DATEDIFF(d.departure_date, {string.Format(VietnamDay, "GREATEST(p.paid_at, COALESCE(c.moved_at, p.paid_at))")})
                AS days_before
        FROM tour_departures d
        JOIN tours t ON t.id = d.tour_id
        JOIN branches b ON b.id = t.operating_branch_id JOIN regions r ON r.id = b.region_id
        JOIN tour_booking_details td ON td.tour_departure_id = d.id
        JOIN booking_items i ON i.id = td.booking_item_id AND i.status IN (@confirmed, @completed)
        JOIN (SELECT booking_id, MAX(paid_at) AS paid_at FROM payments WHERE status = @succeeded
              GROUP BY booking_id) p ON p.booking_id = i.booking_id
        LEFT JOIN (SELECT booking_id, to_departure_id, MAX(created_at) AS moved_at FROM booking_changes
              WHERE change_type = @dateChange GROUP BY booking_id, to_departure_id) c
            ON c.booking_id = i.booking_id AND c.to_departure_id = d.id
        """;

    /// <summary>Departures still on sale (open or guaranteed, leaving after today) of published tours, with the
    /// guests already paid.</summary>
    public async Task<IReadOnlyList<ForecastTarget>> TargetsAsync(DateOnly today, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand($"""
            SELECT d.id, d.tour_id, r.code AS region, t.duration_days, d.departure_date, d.capacity, d.min_guests,
                COALESCE(paid.guests, 0) AS paid_now
            FROM tour_departures d
            JOIN tours t ON t.id = d.tour_id
            JOIN branches b ON b.id = t.operating_branch_id JOIN regions r ON r.id = b.region_id
            LEFT JOIN (SELECT departure_id, SUM(guests) AS guests FROM ({PaidOrders}) o GROUP BY departure_id) paid
                ON paid.departure_id = d.id
            WHERE t.status = @published AND d.status IN (@open, @guaranteed) AND d.departure_date > @today
            ORDER BY d.departure_date, d.id
            """, connection);
        AddStatuses(command);
        command.Parameters.AddWithValue("@published", AdminTourStatus.Published);
        command.Parameters.AddWithValue("@open", DepartureStatus.Open);
        command.Parameters.AddWithValue("@guaranteed", DepartureStatus.Guaranteed);
        command.Parameters.AddWithValue("@today", today);
        return await command.ReadAllAsync(r => new ForecastTarget(r.GetUInt64("id"), r.GetUInt64("tour_id"),
            r.GetString("region"), r.GetInt32("duration_days"), r.GetDateOnly("departure_date"), r.GetInt32("capacity"),
            r.GetInt32("min_guests"), Convert.ToInt32(r.GetValue(r.GetOrdinal("paid_now")))), ct);
    }

    /// <summary>Curves of departures that already left: real ones, then the simulated history.</summary>
    public async Task<IReadOnlyList<DepartureCurve>> HistoryAsync(DateOnly today, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        var real = await RealCurvesAsync(connection, today, ct);
        return [.. real, .. await SimulatedCurvesAsync(connection, today, ct)];
    }

    private static async Task<IReadOnlyList<DepartureCurve>> RealCurvesAsync(MySqlConnection connection,
        DateOnly today, CancellationToken ct)
    {
        await using var command = new MySqlCommand($"SELECT * FROM ({PaidOrders}) o WHERE o.departure_date < @today",
            connection);
        AddStatuses(command);
        command.Parameters.AddWithValue("@today", today);
        var rows = await command.ReadAllAsync(r => (Departure: r.GetUInt64("departure_id"), Tour: r.GetUInt64("tour_id"),
            Region: r.GetString("region"), Duration: r.GetInt32("duration_days"), Date: r.GetDateOnly("departure_date"),
            Capacity: r.GetInt32("capacity"), Min: r.GetInt32("min_guests"),
            Guests: Convert.ToInt32(r.GetValue(r.GetOrdinal("guests"))),
            DaysBefore: Math.Max(0, Convert.ToInt32(r.GetValue(r.GetOrdinal("days_before"))))), ct);
        return rows.GroupBy(r => r.Departure).Select(g =>
        {
            var first = g.First();
            return new DepartureCurve(first.Tour, first.Region, first.Duration, first.Date, first.Capacity, first.Min,
                Cumulative(g.Select(r => (r.DaysBefore, r.Guests))), false);
        }).ToList();
    }

    /// <summary>Running totals from the earliest booking day to the day of departure, plus the day of departure.
    /// </summary>
    private static IReadOnlyList<CurvePoint> Cumulative(IEnumerable<(int DaysBefore, int Guests)> orders)
    {
        var total = 0;
        var points = orders.GroupBy(o => o.DaysBefore).OrderByDescending(g => g.Key)
            .Select(g => new CurvePoint(g.Key, total += g.Sum(o => o.Guests))).ToList();
        if (points.Count == 0 || points[^1].DaysBefore != 0) points.Add(new CurvePoint(0, total));
        return points;
    }

    private static async Task<IReadOnlyList<DepartureCurve>> SimulatedCurvesAsync(MySqlConnection connection,
        DateOnly today, CancellationToken ct)
    {
        await using var command = new MySqlCommand("""
            SELECT h.tour_id, r.code AS region, t.duration_days, h.departure_date, h.capacity, h.min_guests,
                h.days_before, h.cumulative_paid
            FROM departure_booking_history h
            JOIN tours t ON t.id = h.tour_id
            JOIN branches b ON b.id = t.operating_branch_id JOIN regions r ON r.id = b.region_id
            WHERE h.is_simulated = 1 AND h.departure_date < @today
            ORDER BY h.tour_id, h.departure_date, h.days_before DESC
            """, connection);
        command.Parameters.AddWithValue("@today", today);
        var rows = await command.ReadAllAsync(r => (Tour: r.GetUInt64("tour_id"), Region: r.GetString("region"),
            Duration: r.GetInt32("duration_days"), Date: r.GetDateOnly("departure_date"),
            Capacity: r.GetInt32("capacity"), Min: r.GetInt32("min_guests"),
            Point: new CurvePoint(r.GetInt32("days_before"), r.GetInt32("cumulative_paid"))), ct);
        return rows.GroupBy(r => (r.Tour, r.Date)).Select(g =>
        {
            var first = g.First();
            return new DepartureCurve(first.Tour, first.Region, first.Duration, first.Date, first.Capacity, first.Min,
                g.Select(r => r.Point).ToList(), true);
        }).ToList();
    }

    private static void AddStatuses(MySqlCommand command)
    {
        command.Parameters.AddWithValue("@confirmed", BookingItemStatus.Confirmed);
        command.Parameters.AddWithValue("@completed", BookingItemStatus.Completed);
        command.Parameters.AddWithValue("@succeeded", PaymentStatus.Succeeded);
        command.Parameters.AddWithValue("@dateChange", BookingChangeType.DateChange);
    }
}
