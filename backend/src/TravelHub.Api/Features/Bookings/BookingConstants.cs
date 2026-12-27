namespace TravelHub.Api.Features.Bookings;

public static class ServiceType
{
    public const string Tour = "tour";
    public const string Hotel = "hotel";
    public const string Flight = "flight";

    public static readonly IReadOnlySet<string> All = new HashSet<string> { Tour, Hotel, Flight };
}

/// <summary>Order-level status (bookings.status).</summary>
public static class BookingStatus
{
    public const string Pending = "pending";
    public const string Confirmed = "confirmed";
    public const string Cancelled = "cancelled";
    public const string Completed = "completed";

    /// <summary>Every order holds one service, so the order status mirrors its single item.</summary>
    public static string FromItemStatus(string itemStatus) => itemStatus switch
    {
        BookingItemStatus.Confirmed => Confirmed,
        BookingItemStatus.Completed => Completed,
        BookingItemStatus.Cancelled or BookingItemStatus.Failed => Cancelled,
        _ => Pending,
    };
}

/// <summary>Service-level status (booking_items.status).</summary>
public static class BookingItemStatus
{
    /// <summary>Seats are held (tour or flight deal) until the payment deadline.</summary>
    public const string Pending = "pending";
    /// <summary>Hotel/flight quote sent to the partner; nothing is guaranteed until they confirm.</summary>
    public const string AwaitingSupplier = "awaiting_supplier";
    /// <summary>Hotel/flight: the partner confirmed; the customer still has to pay.</summary>
    public const string AwaitingPayment = "awaiting_payment";
    public const string Confirmed = "confirmed";
    public const string Cancelled = "cancelled";
    public const string Completed = "completed";
    /// <summary>The partner declined (no room/seat at the quoted price).</summary>
    public const string Failed = "failed";

    public static readonly IReadOnlySet<string> All =
        new HashSet<string> { Pending, AwaitingSupplier, AwaitingPayment, Confirmed, Cancelled, Completed, Failed };

    public static readonly IReadOnlySet<string> Open =
        new HashSet<string> { Pending, AwaitingSupplier, AwaitingPayment };

    public static string InitialFor(bool holdsSeats) => holdsSeats ? Pending : AwaitingSupplier;
}

public static class PaymentProvider
{
    public const string Simulated = "simulated";
    public const string VnPay = "vnpay";
    public const string SePay = "sepay";
    public const string SimulatedTransactionPrefix = "SIM-";
}

public static class PaymentStatus
{
    public const string Succeeded = "succeeded";
    public const string Failed = "failed";
    /// <summary>
    /// VNPAY collected money but the hold had already expired and seats were released.
    /// Requires manual refund via the VNPAY merchant dashboard.
    /// </summary>
    public const string RefundNeeded = "refund_needed";
}

public static class PassengerType
{
    public const string Adult = "adult";
    public const string Child = "child";
    /// <summary>Under <see cref="BookingLimits.InfantMaxAgeYears"/> on the departure date; travels on an adult's lap.</summary>
    public const string Infant = "infant";
}

/// <summary>refunds.status (001). Simulated payments move no money, so their refunds succeed at once.</summary>
public static class RefundStatus
{
    public const string Pending = "pending";
    public const string Succeeded = "succeeded";
    /// <summary>Set by a manager when the VNPAY refund could not be made (ROADMAP 7.2); final, like Succeeded.</summary>
    public const string Failed = "failed";

    public static readonly IReadOnlySet<string> All = new HashSet<string> { Pending, Succeeded, Failed };
}

/// <summary>refunds.reason written by the system (customers and staff write their own otherwise).</summary>
public static class RefundReasons
{
    public const string LatePayment = "VNPAY thu tiền sau khi đơn đã hủy (hết hạn giữ chỗ), hoàn toàn bộ";
    public const string DuplicatePayment = "Khách thanh toán trùng cho đơn đã thanh toán, hoàn toàn bộ khoản trùng";

    /// <summary>refunds.reason column width.</summary>
    public const int MaxLength = 500;

    /// <summary>Cut to fit: the departure's own reason may already use the whole column.</summary>
    public static string DepartureCancelled(string reason)
    {
        var text = $"Công ty hủy chuyến: {reason}";
        return text.Length <= MaxLength ? text : text[..(MaxLength - 1)] + "…";
    }
}

public static class BookingLimits
{
    /// <summary>Adults + children (seat-taking travellers); infants are capped by the adult count instead.</summary>
    public const int MaxTourTravelers = 20;
    public const int InfantMaxAgeYears = 2;
    public const int MaxFlightPassengers = 9;
    public const int MaxNights = 30;
    public const int MaxRooms = 10;
    public const int MinNameLength = 2;
    public const int MaxNameLength = 160;
    /// <summary>booking_passengers.note (migration 025).</summary>
    public const int MaxPassengerNoteLength = 200;
    public const int MaxConfirmationCodeLength = 120;
    public const int MaxStaffListSize = 200;
    public const int MaxIdempotencyKeyLength = 160;
    public const int ExpiredHoldBatchSize = 100;
}

/// <summary>bookings.payment_plan (migration 032).</summary>
public static class PaymentPlan
{
    public const string Full = "full";
    public const string Deposit = "deposit";

    public static readonly IReadOnlySet<string> All = new HashSet<string> { Full, Deposit };
}

/// <summary>payments.purpose (migration 032): what one payment was for.</summary>
public static class PaymentPurpose
{
    public const string Full = "full";
    public const string Deposit = "deposit";
    public const string Balance = "balance";
}
