namespace TravelHub.Api.Features.Bookings;

/// <param name="Note">Optional special need (diet, allergy, health), at most 200 characters. Sensitive: shown only on
/// the customer's order and the group list, never in emails, statistics or the assistant.</param>
public sealed record PassengerInput(string? FullName, string? PassengerType, DateOnly? BirthDate, string? Note = null);

/// <param name="InfantCount">Optional for older clients; infants need a birth date in Passengers.</param>
/// <param name="PaymentPlan">"full" (default) or "deposit" (DepositRules: 400 when not allowed).</param>
/// <param name="FareClass">The class the customer confirmed (from the quote); another class now means 409 with the
/// new price. Ignored unless seats are sold by class.</param>
public sealed record CreateTourBookingRequest(string? DepartureId, int AdultCount, int ChildCount,
    IReadOnlyList<PassengerInput>? Passengers, int InfantCount = 0, BookingContactInput? Contact = null,
    string? PromotionCode = null, BookingInvoiceInput? Invoice = null, string? PaymentPlan = null,
    string? FareClass = null);

/// <summary>Prices a tour order exactly as creating it would, without holding seats or using the promotion.</summary>
public sealed record TourQuoteRequest(string? DepartureId, int AdultCount, int ChildCount, int InfantCount = 0,
    string? PromotionCode = null);

/// <param name="SeatsLeft">Seats still free on the departure now, so the page can say when it changed.</param>
/// <param name="Deposit">Set when the departure allows "Đặt cọc": the amount and when the rest is due.</param>
/// <param name="DepositRefusal">Why the deposit is not offered (under 15 days, promotional date…).</param>
/// <param name="Fare">The fare class this party gets now; null when seats are not sold by class.</param>
public sealed record TourQuoteDto(IReadOnlyList<PriceLineDto> PriceLines, decimal Subtotal, decimal Discount,
    decimal Total, int SeatsLeft, DepositOfferDto? Deposit = null, string? DepositRefusal = null,
    TourFareDto? Fare = null);

/// <param name="BalanceDueDate">Last Vietnam day to pay the rest; overdue from the next day.</param>
public sealed record DepositOfferDto(decimal Amount, decimal Balance, DateOnly BalanceDueDate);

public sealed record CreateHotelBookingRequest(string? RoomTypeId, DateOnly? CheckIn, DateOnly? CheckOut,
    int RoomCount, int GuestCount, string? LeadGuestName, BookingContactInput? Contact = null,
    string? PromotionCode = null, BookingInvoiceInput? Invoice = null);

public sealed record CreateFlightBookingRequest(string? OfferId, IReadOnlyList<PassengerInput>? Passengers,
    BookingContactInput? Contact = null, string? PromotionCode = null, BookingInvoiceInput? Invoice = null);

/// <summary>
/// Đặt hộ: who SàiHành contacts about the order when it is not the account holder. Null = the account.
/// </summary>
public sealed record BookingContactInput(string? FullName, string? Phone, string? Email);

/// <summary>The contact stored on an order booked for someone else (migration 020).</summary>
public sealed record BookingContactDto(string FullName, string Phone, string? Email);

public sealed record PriceLineDto(string Label, int Quantity, decimal UnitPrice, decimal Amount);

/// <param name="Id">The traveller's row id; staff pick travellers by it ("Hủy bớt khách").</param>
public sealed record PassengerDto(string FullName, string PassengerType, DateOnly? BirthDate, string? Note = null,
    string? Id = null);

/// <summary>One change made to the order after booking (partial cancellation, date change).</summary>
/// <param name="AmountDelta">Money returned to the customer is negative.</param>
public sealed record BookingChangeDto(DateTime At, string Type, string Summary, decimal AmountDelta);

public sealed record BookingCustomerDto(string Id, string FullName, string Email, string? Phone);

public sealed record BookingSummaryDto(
    string Id,
    string Code,
    string ServiceType,
    string Status,
    string ItemStatus,
    string Title,
    string? Subtitle,
    DateOnly? StartDate,
    decimal Total,
    DateTime CreatedAt,
    DateTime? HoldExpiresAt,
    BookingCustomerDto? Customer,
    /// <summary>Tours: the departure's status (open, guaranteed, in_progress, completed…); null otherwise.</summary>
    string? DepartureStatus = null,
    /// <summary>Partner orders confirmed by staff: pay before this (UTC, migration 027); null otherwise.</summary>
    DateTime? PaymentDueAt = null,
    /// <summary>How the order is paid: plan, deposit, collected so far, still owed and its deadline (migration 032).
    /// </summary>
    BookingPaymentDto? Payment = null);

/// <param name="AmountPaid">Collected (succeeded payments) less refunds owed or made.</param>
/// <param name="BalanceDue">Still owed; 0 when paid in full.</param>
/// <param name="BalanceDueAt">UTC instant the balance becomes overdue (end of the due day, Vietnam time).</param>
/// <param name="OrderValue">The order's value after changes (null = the booked total).</param>
public sealed record BookingPaymentDto(string Plan, decimal? DepositAmount, decimal AmountPaid, decimal BalanceDue,
    DateTime? BalanceDueAt, decimal? OrderValue = null);

/// <summary>One payment of the order (the history on the admin order page).</summary>
public sealed record PaymentRecordDto(string Id, string Provider, string Purpose, decimal Amount, string Status,
    DateTime? PaidAt, DateTime CreatedAt);

public sealed record BookingDetailDto(
    string Id,
    string Code,
    string ServiceType,
    string Status,
    string ItemStatus,
    string Title,
    string? Subtitle,
    DateOnly? StartDate,
    DateOnly? EndDate,
    decimal Subtotal,
    decimal DiscountTotal,
    decimal Total,
    string? SupplierConfirmationCode,
    string? Terms,
    DateTime CreatedAt,
    DateTime? HoldExpiresAt,
    DateTime? PaidAt,
    IReadOnlyList<PriceLineDto> PriceLines,
    IReadOnlyList<PassengerDto> Passengers,
    BookingCustomerDto? Customer,
    bool CanCancel,
    bool CanPay,
    /// <summary>Set only when cancelling now costs a fee (a paid tour): what would be kept and refunded.</summary>
    CancellationQuoteDto? CancellationQuote = null,
    bool NonRefundable = false,
    /// <summary>Set when the order was booked for someone else; otherwise contact the account holder.</summary>
    BookingContactDto? Contact = null,
    /// <summary>Set when a company VAT invoice was asked for (migration 022).</summary>
    BookingInvoiceDto? Invoice = null,
    /// <summary>The booked tour, for "Đặt lại" once the hold ran out; null for hotels and flights.</summary>
    string? TourId = null,
    /// <summary>
    /// Server clock (UTC) when this answer was built: the page counts down to HoldExpiresAt against it, so a wrong
    /// device clock cannot show time that is not there. Set on customer reads only.
    /// </summary>
    DateTime? ServerNow = null,
    /// <summary>Hold length (minutes) for orders that hold seats, from the server setting; null otherwise.</summary>
    int? HoldMinutes = null,
    /// <summary>Tours: the departure's status, so the customer sees "Đảm bảo khởi hành" and the like.</summary>
    string? DepartureStatus = null,
    /// <summary>CanPay and the server allows simulated payment (Booking:SimulatedPaymentEnabled).</summary>
    bool CanPaySimulated = false,
    /// <summary>CanPay in full and SePay is configured (SePay:MerchantId and keys); false hides the SePay button.
    /// </summary>
    bool CanPaySePay = false,
    /// <summary>Partner orders confirmed by staff: pay before this (UTC, migration 027); null otherwise.</summary>
    DateTime? PaymentDueAt = null,
    /// <summary>Tours: the program sold (snapshot), or the current one on older orders (IsCurrent).</summary>
    TourProgramDto? Program = null,
    /// <summary>Changes after booking, shown to the customer as "Lịch sử thay đổi".</summary>
    IReadOnlyList<BookingChangeDto>? Changes = null,
    BookingPaymentDto? Payment = null,
    /// <summary>A confirmed deposit order still owing before its deadline: "Thanh toán phần còn lại".</summary>
    bool CanPayBalance = false,
    /// <summary>What the next payment asks for (deposit, total or balance); null when nothing is due.</summary>
    decimal? AmountDueNow = null,
    /// <summary>Every payment of the order, oldest first (staff reads only).</summary>
    IReadOnlyList<PaymentRecordDto>? Payments = null,
    /// <summary>Tours: the fare class bought ("Tiêu chuẩn" for orders before fare classes); null otherwise.</summary>
    string? FareClassName = null);

/// <summary>
/// IdempotencyKey lets a retried simulated-pay request return the same result instead of paying twice.
/// Gateway selects the payment method: "vnpay" redirects to VNPAY; anything else uses the simulated flow.
/// </summary>
/// <param name="ExpectedRefund">The refund the customer saw (BookingDetailDto.CancellationQuote); required to
/// cancel a paid tour so a fee that changed meanwhile is never charged silently. Ignored for unpaid orders.</param>
public sealed record CancelBookingRequest(decimal? ExpectedRefund);

public sealed record PayBookingRequest(string? IdempotencyKey, string? Gateway);

/// <summary>
/// Discriminated response from POST /api/bookings/{id}/pay.
/// Type "confirmed": simulated payment succeeded inline; Booking is non-null.
/// Type "redirect": VNPAY gateway requires a browser redirect; RedirectUrl is non-null.
/// </summary>
public sealed record PayBookingResponse(string Type, BookingDetailDto? Booking, string? RedirectUrl,
    IReadOnlyDictionary<string, string>? FormFields = null)
{
    public static PayBookingResponse Confirmed(BookingDetailDto booking) =>
        new("confirmed", booking, null);
    public static PayBookingResponse Redirect(string url) =>
        new("redirect", null, url);
    public static PayBookingResponse FormPost(string url, IReadOnlyDictionary<string, string> fields) =>
        new("form_post", null, url, fields);
}

/// <summary>
/// Frozen at order time in booking_items.price_snapshot so later catalogue edits never change an order.
/// </summary>
/// <param name="NonRefundable">Copied from the departure or room rate when ordering (migration 019); orders
/// placed before it read as false.</param>
/// <param name="Program">Tours: itinerary and inclusions at order time (plan-biz-6, 6a); null on older orders.</param>
public sealed record BookingSnapshot(string Title, string? Subtitle, DateOnly? StartDate, DateOnly? EndDate,
    IReadOnlyList<PriceLineDto> PriceLines, string? Terms, bool NonRefundable = false, TourProgram? Program = null);
