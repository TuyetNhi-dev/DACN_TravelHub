using System.Text;
using MySqlConnector;
using TravelHub.Api.Data;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Bookings;
using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.AdminAssistant;

/// <summary>Read-only SQL of the assistant tools; every query takes the scope from the session.</summary>
public sealed class AdminAssistantRepository(MySqlConnectionFactory connections)
{
    public const int MaxRows = 30;

    /// <summary>Departures still selling whose cut-off is passed or within <paramref name="warningDays"/>.</summary>
    public async Task<IReadOnlyList<DepartureCutOffRow>> CutOffDeparturesAsync(ScopeSet scope, DateOnly today,
        int warningDays, CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        var sql = new StringBuilder("""
            SELECT d.id, t.code, t.title, d.departure_date, d.status, d.sales_close_days, d.capacity, d.reserved_seats
            FROM tour_departures d JOIN tours t ON t.id = d.tour_id
            WHERE d.status IN (@open, @guaranteed) AND d.departure_date > @today
                AND DATEDIFF(d.departure_date, @today) <= d.sales_close_days + @warning
            """);
        ScopeSql.AppendBranchFilter(sql, command, "d.operating_branch_id", scope);
        command.CommandText = sql.Append(" ORDER BY d.departure_date, d.id LIMIT @limit").ToString();
        command.Parameters.AddWithValue("@open", DepartureStatus.Open);
        command.Parameters.AddWithValue("@guaranteed", DepartureStatus.Guaranteed);
        command.Parameters.AddWithValue("@today", today);
        command.Parameters.AddWithValue("@warning", warningDays);
        command.Parameters.AddWithValue("@limit", MaxRows);
        return await command.ReadAllAsync(r => new DepartureCutOffRow(r.GetId("id"), r.GetString("code"),
            r.GetString("title"), r.GetDateOnly("departure_date"), r.GetString("status"), r.GetInt32("sales_close_days"),
            r.GetInt32("capacity"), r.GetInt32("reserved_seats")), ct);
    }

    /// <summary>Hotel and flight orders still awaiting the partner although placed before <paramref name="before"/>.
    /// Same selling-branch rule as the order list: online orders (no branch) belong to the nationwide scope.</summary>
    public async Task<IReadOnlyList<PartnerOverdueRow>> PartnerOverdueAsync(ScopeSet scope, DateTime before,
        CancellationToken ct)
    {
        await using var connection = await connections.OpenAsync(ct);
        await using var command = new MySqlCommand { Connection = connection };
        var sql = new StringBuilder("""
            SELECT b.id, b.booking_code, i.service_type, b.created_at
            FROM booking_items i JOIN bookings b ON b.id = i.booking_id
            WHERE i.status = @awaiting AND b.created_at < @before
            """);
        ScopeSql.AppendBranchFilter(sql, command, "b.selling_branch_id", scope);
        command.CommandText = sql.Append(" ORDER BY b.created_at, b.id LIMIT @limit").ToString();
        command.Parameters.AddWithValue("@awaiting", BookingItemStatus.AwaitingSupplier);
        command.Parameters.AddWithValue("@before", before);
        command.Parameters.AddWithValue("@limit", MaxRows);
        return await command.ReadAllAsync(r => new PartnerOverdueRow(r.GetId("id"), r.GetString("booking_code"),
            r.GetString("service_type"), r.GetUtcDateTime("created_at")), ct);
    }
}
