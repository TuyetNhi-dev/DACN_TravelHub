namespace TravelHub.Api.Features.Bookings;

public static class BookingMapper
{
    public static BookingDetailDto ToDetail(BookingDetailRow row, bool canCancel, bool canPay, bool includeCustomer,
        CancellationQuoteDto? cancellationQuote = null, DateTime? serverNow = null)
    {
        var summary = row.Summary;
        return new BookingDetailDto(
            summary.Id,
            summary.Code,
            summary.ServiceType,
            summary.Status,
            summary.ItemStatus,
            summary.Title,
            summary.Subtitle,
            summary.StartDate,
            row.Snapshot?.EndDate,
            row.Subtotal,
            row.DiscountTotal,
            summary.Total,
            row.ConfirmationCode,
            row.Snapshot?.Terms,
            summary.CreatedAt,
            summary.HoldExpiresAt,
            row.PaidAt,
            row.Snapshot?.PriceLines ?? [],
            row.Passengers,
            includeCustomer ? summary.Customer : null,
            canCancel,
            canPay,
            cancellationQuote,
            row.Snapshot?.NonRefundable ?? false,
            row.Contact,
            row.Invoice,
            row.TourId,
            serverNow,
            DepartureStatus: summary.DepartureStatus,
            PaymentDueAt: summary.PaymentDueAt,
            Program: row.Program,
            Changes: row.Changes ?? [],
            Payment: summary.Payment,
            Payments: includeCustomer ? row.Payments ?? [] : null,
            FareClassName: row.FareClassName);
    }
}
