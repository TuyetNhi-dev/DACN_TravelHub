namespace TravelHub.Api.Features.Bookings;

public sealed record DepartureState(string Status, DateOnly DepartureDate, int Capacity, int ReservedSeats,
    int SalesCloseDays = Tours.DepartureSales.DefaultCloseDays)
{
    public bool IsOnSale(DateOnly today) =>
        Tours.DepartureSales.IsOnSale(Status, DepartureDate, SalesCloseDays, today);
}

public sealed record TourPricingRow(string TourTitle, string TourCode, ulong OperatingBranchId,
    string DepartureFrom, DateOnly DepartureDate, DateOnly ReturnDate, decimal AdultPrice, decimal? ChildPrice,
    decimal? InfantPrice, bool NonRefundable, ulong TourId = 0);

public sealed record HotelQuoteRow(string RoomTypeName, string HotelName, string City, int MaxGuests,
    ulong? OfferId, decimal? NightlyPrice, string? Terms, bool NonRefundable);

public sealed record FlightQuoteRow(ulong FlightId, ulong OfferId, string FlightNumber, string Airline,
    string OriginCode, string OriginCity, string DestinationCode, string DestinationCity,
    DateTime DepartAt, DateTime ArriveAt, string CabinClass, decimal Price, string? Terms,
    int? RemainingSeats = null)
{
    /// <summary>A deal: the quote comes from SàiHành's seat allotment and is confirmed on payment.</summary>
    public bool IsDeal => RemainingSeats is not null;
}

/// <summary>HoldExpiresAt (UTC) is set for seat holds only (tours, flight deals): when unpaid seats go back.</summary>
/// <param name="Discount">Taken off Quote.Total by a mã giảm giá; the order total is what the customer pays.</param>
/// <param name="DepositAmount">Set with the deposit plan (migration 032): what the hold asks the customer to pay.
/// </param>
public sealed record NewBooking(ulong CustomerId, ulong? SellingBranchId, string ServiceType, PriceQuote Quote,
    BookingSnapshot Snapshot, DateTime? HoldExpiresAt = null, BookingContactDto? Contact = null, decimal Discount = 0,
    BookingInvoiceDto? Invoice = null, string PaymentPlan = Bookings.PaymentPlan.Full, decimal? DepositAmount = null)
{
    public bool HoldsSeats => BookingLifecycle.HoldsSeats(ServiceType, HoldExpiresAt);
}

/// <summary>Item locked FOR UPDATE while its status changes, so two operators cannot act on it at once.</summary>
public sealed record LockedItem(ulong BookingId, ulong ItemId, ulong CustomerId, ulong? SellingBranchId,
    string ServiceType, string Status, ulong? DepartureId, int Seats, DateOnly? StartDate, DateOnly? EndDate,
    DateTime? HoldExpiresAt = null, decimal Total = 0, ulong? FlightOfferId = null, bool NonRefundable = false,
    DateTime? PaymentDueAt = null, BookingSnapshot? Snapshot = null, decimal Subtotal = 0, decimal Discount = 0,
    string PaymentPlan = Bookings.PaymentPlan.Full, decimal? DepositAmount = null, decimal BalanceDue = 0,
    DateTime? BalanceDueAt = null, decimal? OrderValue = null)
{
    public bool HoldsSeats => BookingLifecycle.HoldsSeats(ServiceType, HoldExpiresAt);

    /// <summary>What a cancellation or change settles against: a deposit order its value after changes; a
    /// paid-in-full order the booked total, exactly as before deposits existed.</summary>
    public decimal SettlementValue => CancellationPolicy.SettlementValue(PaymentPlan, Total, OrderValue);
}
