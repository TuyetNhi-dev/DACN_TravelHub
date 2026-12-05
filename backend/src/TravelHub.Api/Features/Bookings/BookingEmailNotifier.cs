using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Email;
using TravelHub.Api.Configuration;

namespace TravelHub.Api.Features.Bookings;

/// <summary>
/// Sends booking emails after the order is committed. A mail failure is logged and never undoes or fails the order:
/// the booking page always shows the same information.
/// </summary>
public sealed class BookingEmailNotifier(
    BookingRepository repository,
    IEmailSender sender,
    IOptions<EmailOptions> options,
    ILogger<BookingEmailNotifier> logger)
{
    public Task SendHoldCreatedAsync(ulong bookingId, CancellationToken ct) =>
        SendAsync(bookingId, "hold", (booking, customer, baseUrl) => booking.HoldExpiresAt is { } deadline
            ? BookingEmail.BuildHoldCreated(booking, customer, deadline, baseUrl)
            : null, ct);

    public Task SendPaymentReceivedAsync(ulong bookingId, CancellationToken ct) =>
        SendAsync(bookingId, "receipt", BookingEmail.BuildPaymentReceived, ct);

    /// <param name="refund">Owed back to the customer (0: nothing); null when the order was never paid.</param>
    public Task SendCancelledAsync(ulong bookingId, decimal? refund, string? reason, CancellationToken ct) =>
        SendAsync(bookingId, "cancelled", (booking, customer, baseUrl) =>
            BookingEmail.BuildCancelled(booking, customer, refund, reason, baseUrl), ct);

    public Task SendRefundCompletedAsync(ulong bookingId, decimal amount, CancellationToken ct) =>
        SendAsync(bookingId, "refund", (booking, customer, baseUrl) =>
            BookingEmail.BuildRefundCompleted(booking, customer, amount, baseUrl), ct);

    private async Task SendAsync(ulong bookingId, string kind,
        Func<BookingDetailDto, BookingCustomerDto, string, EmailMessage?> build, CancellationToken ct)
    {
        try
        {
            var row = await repository.FindDetailAsync(bookingId, ct);
            var booking = row is null ? null : BookingMapper.ToDetail(row, false, false, includeCustomer: true);
            if (booking?.Customer is not { } owner)
            {
                logger.LogWarning("Booking {Kind} email for booking {BookingId} was not sent", kind, bookingId);
                return;
            }
            foreach (var recipient in BookingEmail.Recipients(owner, booking.Contact))
            {
                var message = build(booking, recipient, options.Value.FrontendBaseUrl);
                // One failed address must not stop the other one; neither address is logged.
                if (message is null || !await sender.SendAsync(message, ct))
                    logger.LogWarning("Booking {Kind} email for booking {BookingId} was not sent", kind, bookingId);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The order is already committed; failing the request now would make the customer retry and double-book.
            logger.LogError(ex, "Booking {Kind} email for booking {BookingId} failed", kind, bookingId);
        }
    }
}
