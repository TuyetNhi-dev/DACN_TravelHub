using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Admin.Departures;

public sealed record AdminDepartureDto(string Id, string TourId, string TourCode, string TourTitle, string BranchId,
    string BranchName, string DepartureLocationId, string DepartureFrom, DateOnly DepartureDate, DateOnly ReturnDate,
    int Capacity, int ReservedSeats, int MinGuests, decimal AdultPrice, decimal? ChildPrice, string Status,
    bool CanEdit, int ActiveBookings = 0, string? CancelReason = null, decimal? InfantPrice = null,
    bool IsNonRefundable = false, int PaidBookings = 0, decimal PaidTotal = 0, string? MeetingPoint = null,
    string? MeetingTime = null, int PaidGuests = 0, int SalesCloseDays = DepartureSales.DefaultCloseDays,
    Forecast.DepartureForecastDto? Forecast = null, bool ProtectingHighFares = false);

/// <summary>Fields shared by one-day and weekly creation.</summary>
/// <param name="SalesCloseDays">Days before departure when sales close (migration 026); empty means 2.</param>
public sealed record DepartureTermsInput(string? DepartureLocationId, string? OperatingBranchId, int? Capacity,
    int? MinGuests, decimal? AdultPrice, decimal? ChildPrice, decimal? InfantPrice = null,
    bool IsNonRefundable = false, int? SalesCloseDays = null);

/// <param name="InfantPrice">Empty means the departure takes no infants (migration 018).</param>
public sealed record CreateDepartureRequest(DateOnly? DepartureDate, string? DepartureLocationId,
    string? OperatingBranchId, int? Capacity, int? MinGuests, decimal? AdultPrice, decimal? ChildPrice,
    decimal? InfantPrice = null, bool IsNonRefundable = false, string? MeetingPoint = null,
    string? MeetingTime = null, int? SalesCloseDays = null)
{
    public DepartureTermsInput Terms => new(DepartureLocationId, OperatingBranchId, Capacity, MinGuests, AdultPrice,
        ChildPrice, InfantPrice, IsNonRefundable, SalesCloseDays);
}

/// <summary>Weekdays use .NET's numbering: 0 = Sunday … 6 = Saturday.</summary>
public sealed record BulkDeparturesRequest(DateOnly? FromDate, DateOnly? ToDate, IReadOnlyList<int>? Weekdays,
    string? DepartureLocationId, string? OperatingBranchId, int? Capacity, int? MinGuests, decimal? AdultPrice,
    decimal? ChildPrice, decimal? InfantPrice = null, bool IsNonRefundable = false, string? MeetingPoint = null,
    string? MeetingTime = null, int? SalesCloseDays = null)
{
    public DepartureTermsInput Terms => new(DepartureLocationId, OperatingBranchId, Capacity, MinGuests, AdultPrice,
        ChildPrice, InfantPrice, IsNonRefundable, SalesCloseDays);
}

/// <summary>Replaces every term, as for ChildPrice: an omitted InfantPrice stops selling infants, and an omitted
/// meeting point or time clears it (the reminder email then says staff will call).</summary>
/// <param name="MeetingTime">"HH:mm", Vietnam time on the departure day.</param>
public sealed record UpdateDepartureRequest(string? OperatingBranchId, int? Capacity, int? MinGuests,
    decimal? AdultPrice, decimal? ChildPrice, decimal? InfantPrice = null, bool IsNonRefundable = false,
    string? MeetingPoint = null, string? MeetingTime = null, int? SalesCloseDays = null);

/// <summary>Where and when the group meets (migration 025); both optional.</summary>
public sealed record MeetingPlan(string? Point, TimeOnly? Time);

/// <summary>Reason is required when cancelling; it is shown to staff and kept in the audit log.</summary>
public sealed record DepartureStatusRequest(string? Status, string? Reason = null);

public sealed record BulkDeparturesResultDto(int Created, IReadOnlyList<DateOnly> SkippedDates);

public sealed record ValidDepartureTerms(ulong DepartureLocationId, ulong OperatingBranchId, int Capacity,
    int MinGuests, decimal AdultPrice, decimal? ChildPrice, decimal? InfantPrice, bool IsNonRefundable,
    int SalesCloseDays = DepartureSales.DefaultCloseDays);

/// <param name="AtRisk">Only departures whose latest forecast is high or medium risk of ending under min_guests.
/// </param>
public sealed record AdminDepartureFilter(ulong? TourId, DateOnly? From, DateOnly? To, string? Status,
    ulong? BranchId = null, bool AtRisk = false);

/// <summary>
/// Life of a departure: open (on sale) → guaranteed ("Đảm bảo khởi hành": the trip runs, still on sale) → closed
/// ("Chốt danh sách / Ngừng bán": nobody else is taken) → in_progress (on the road) → completed; closed may reopen,
/// and any state before in_progress may end in cancelled (migration 016).
/// </summary>
