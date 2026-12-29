using System.Globalization;

namespace TravelHub.Api.Features.Admin.Audit;

/// <summary>One changed field, values already formatted as text for the log.</summary>
public sealed record AuditChange(string Field, string? Old, string? New);

/// <summary>A row of audit_logs, written in the transaction of the change it describes.</summary>
/// <param name="ActorId">Null for a system action (a scheduled job, migration 032).</param>
public sealed record AuditEntry(ulong? ActorId, string Action, string EntityType, string EntityId, ulong? BranchId,
    ulong? RegionId, string Summary, IReadOnlyList<AuditChange>? Changes);

public static class AuditEntities
{
    public const string Tour = "tour";
    public const string Departure = "departure";
    public const string Booking = "booking";
    public const string ServiceRequest = "service_request";
    public const string StaffAssignment = "staff_assignment";
    public const string User = "user";
    public const string Hotel = "hotel";
    public const string FlightOffer = "flight_offer";
    public const string Promotion = "promotion";
    public const string Forecast = "forecast";

    public static readonly IReadOnlySet<string> All =
        new HashSet<string> { Tour, Departure, Booking, ServiceRequest, StaffAssignment, User, Hotel, FlightOffer,
        Promotion, Forecast };
}

public static class AuditActions
{
    public const string TourCreate = "tour.create";
    public const string TourUpdate = "tour.update";
    public const string TourStatus = "tour.status";
    public const string TourClone = "tour.clone";
    public const string TourImages = "tour.images";
    public const string TourItinerary = "tour.itinerary";
    public const string TourInclusions = "tour.inclusions";
    public const string DepartureCreate = "departure.create";
    public const string DepartureBulkCreate = "departure.bulk_create";
    public const string DepartureUpdate = "departure.update";
    public const string DepartureStatus = "departure.status";
    /// <summary>Reads, not changes: the group list holds passengers' personal and health notes.</summary>
    public const string ManifestView = "departure.manifest_view";
    public const string ManifestExport = "departure.manifest_export";
    public const string BookingConfirm = "booking.confirm";
    public const string BookingReject = "booking.reject";
    public const string BookingComplete = "booking.complete";
    public const string BookingCancel = "booking.cancel";
    public const string BookingNote = "booking.note";
    public const string BookingRefund = "booking.refund";
    public const string BookingInvoice = "booking.invoice";
    public const string BookingCheckIn = "booking.check_in";
    public const string BookingCheckInUndo = "booking.check_in_undo";
    public const string BookingReminderPreview = "booking.reminder_preview";
    public const string BookingDateChange = "booking.date_change";
    public const string RequestStatus = "service_request.status";
    public const string RequestNote = "service_request.note";
    public const string RequestAssign = "service_request.assign";
    public const string RequestReply = "service_request.reply";
    public const string RequestReplyResend = "service_request.reply_resend";
    public const string StaffAssign = "staff.assign";
    public const string StaffRevoke = "staff.revoke";
    public const string UserLock = "user.lock";
    public const string UserUnlock = "user.unlock";
    public const string HotelCreate = "hotel.create";
    public const string HotelUpdate = "hotel.update";
    public const string RoomTypeCreate = "hotel.room_type_create";
    public const string RoomTypeUpdate = "hotel.room_type_update";
    public const string HotelOfferCreate = "hotel.offer_create";
    public const string HotelOfferUpdate = "hotel.offer_update";
    public const string FlightAllotment = "flight_offer.allotment";
    public const string FlightFeatured = "flight_offer.featured";
    public const string FlightStatus = "flight_offer.status";
    public const string PromotionCreate = "promotion.create";
    public const string PromotionUpdate = "promotion.update";
    public const string ForecastRecompute = "forecast.recompute";

    public static readonly IReadOnlySet<string> All = new HashSet<string>
    {
        TourCreate, TourUpdate, TourStatus, TourClone, TourImages, TourItinerary, TourInclusions, DepartureCreate,
        DepartureBulkCreate, DepartureUpdate, DepartureStatus, ManifestView, ManifestExport, BookingConfirm, BookingReject, BookingComplete,
        BookingCancel, BookingNote, BookingRefund,
        BookingInvoice, BookingCheckIn, BookingCheckInUndo, BookingReminderPreview, BookingDateChange,
        RequestStatus, RequestNote, RequestAssign, RequestReply, RequestReplyResend,
        StaffAssign, StaffRevoke, UserLock, UserUnlock, HotelCreate, HotelUpdate, RoomTypeCreate,
        RoomTypeUpdate, HotelOfferCreate, HotelOfferUpdate, FlightAllotment, FlightFeatured, FlightStatus,
        PromotionCreate, PromotionUpdate, ForecastRecompute,
    };
}

/// <summary>Builds the "what changed" part of an entry from two snapshots of the same fields.</summary>
public static class AuditChanges
{
    // Defence in depth: no caller passes these, but a secret must never end up in a log row.
    private static readonly string[] SensitiveFragments = ["password", "hash", "token", "secret"];

    /// <summary>Only fields whose value differs, in the order of <paramref name="after"/>; null when none.</summary>
    public static IReadOnlyList<AuditChange>? Diff(IReadOnlyDictionary<string, object?> before,
        IReadOnlyDictionary<string, object?> after)
    {
        var changes = after
            .Where(pair => !IsSensitive(pair.Key))
            .Select(pair => new AuditChange(pair.Key, Text(before.GetValueOrDefault(pair.Key)), Text(pair.Value)))
            .Where(change => change.Old != change.New)
            .ToList();
        return changes.Count == 0 ? null : changes;
    }

    public static string? Text(object? value) => value switch
    {
        null => null,
        decimal number => number.ToString("0.##", CultureInfo.InvariantCulture),
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        bool flag => flag ? "true" : "false",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString(),
    };

    private static bool IsSensitive(string field) =>
        SensitiveFragments.Any(fragment => field.Contains(fragment, StringComparison.OrdinalIgnoreCase));
}
