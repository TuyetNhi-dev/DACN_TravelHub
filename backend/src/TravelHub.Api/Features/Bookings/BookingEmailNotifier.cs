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

    /// <summary>Partner confirmed: "mời thanh toán trước …" with the deadline staff just set.</summary>
    public Task SendPartnerConfirmedAsync(ulong bookingId, CancellationToken ct) =>
        SendAsync(bookingId, "partner_confirmed", (booking, customer, baseUrl) => booking.PaymentDueAt is { } due
            ? BookingEmail.BuildPartnerConfirmed(booking, customer, due, baseUrl)
            : null, ct);

    public Task SendPassengersCancelledAsync(ulong bookingId, IReadOnlyList<string> names, decimal refund,
        CancellationToken ct) =>
        SendAsync(bookingId, "passengers_cancelled", (booking, customer, baseUrl) =>
            BookingEmail.BuildPassengersCancelled(booking, customer, names, refund, baseUrl), ct);

    public Task SendDateChangedAsync(ulong bookingId, decimal refund, string? meetingPoint, TimeOnly? meetingTime,
        CancellationToken ct) =>
        SendAsync(bookingId, "date_changed", (booking, customer, baseUrl) => BookingEmail.BuildDateChanged(booking,
            customer, refund, new Admin.Departures.MeetingPlan(meetingPoint, meetingTime), baseUrl), ct);

    public Task SendMeetingChangedAsync(ulong bookingId, Admin.Departures.MeetingPlan meeting, CancellationToken ct) =>
        SendAsync(bookingId, "meeting_changed", (booking, customer, baseUrl) =>
            BookingEmail.BuildMeetingChanged(booking, customer, meeting, baseUrl), ct);

    public Task SendPartnerRejectedAsync(ulong bookingId, string reason, CancellationToken ct) =>
        SendAsync(bookingId, "partner_rejected", (booking, customer, baseUrl) =>
            BookingEmail.BuildPartnerRejected(booking, customer, reason, baseUrl), ct);

    public Task SendPaymentReceivedAsync(ulong bookingId, CancellationToken ct) =>
        SendAsync(bookingId, "receipt", BookingEmail.BuildPaymentReceived, ct);

    /// <summary>The one "Nhắc thanh toán phần còn lại" of a deposit order; true when the owner's email went out.
    /// </summary>
    public Task<bool> SendBalanceReminderAsync(ulong bookingId, CancellationToken ct) =>
        SendAsync(bookingId, "balance_reminder", BookingEmail.BuildBalanceReminder, ct);

    /// <param name="refund">Owed back to the customer (0: nothing); null when the order was never paid.</param>
    public Task SendCancelledAsync(ulong bookingId, decimal? refund, string? reason, CancellationToken ct) =>
        SendAsync(bookingId, "cancelled", (booking, customer, baseUrl) =>
            BookingEmail.BuildCancelled(booking, customer, refund, reason, baseUrl), ct);

    public Task SendRefundCompletedAsync(ulong bookingId, decimal amount, CancellationToken ct) =>
        SendAsync(bookingId, "refund", (booking, customer, baseUrl) =>
            BookingEmail.BuildRefundCompleted(booking, customer, amount, baseUrl), ct);

    /// <summary>True when the account holder's email went out (the reminder job marks the order on that).</summary>
    public Task<bool> SendDepartureReminderAsync(ulong bookingId, ReminderTrip trip, CancellationToken ct) =>
        SendAsync(bookingId, "reminder", (booking, customer, baseUrl) =>
            BookingEmail.BuildDepartureReminder(booking, customer, trip, baseUrl), ct);

    /// <summary>
    /// Admin "Gửi nhắc thử": the reminder the account holder would get, sent to the admin's own address only and
    /// marked as a test. Nothing on the order changes.
    /// </summary>
    public async Task<bool> SendReminderPreviewAsync(ulong bookingId, ReminderTrip trip, string toEmail,
        string toName, CancellationToken ct)
    {
        var booking = await LoadAsync(bookingId, ct);
        if (booking?.Customer is not { } owner) return false;
        var mail = BookingEmail.BuildDepartureReminder(booking, owner, trip, options.Value.FrontendBaseUrl);
        return await sender.SendAsync(mail with { ToAddress = toEmail, ToName = toName, Subject = "[Thử] " + mail.Subject },
            ct);
    }

    /// <returns>Whether the account holder's email was sent; the đặt hộ contact's result is only logged.</returns>
    private async Task<bool> SendAsync(ulong bookingId, string kind,
        Func<BookingDetailDto, BookingCustomerDto, string, EmailMessage?> build, CancellationToken ct)
    {
        try
        {
            var booking = await LoadAsync(bookingId, ct);
            if (booking?.Customer is not { } owner)
            {
                logger.LogWarning("Booking {Kind} email for booking {BookingId} was not sent", kind, bookingId);
                return false;
            }
            var ownerSent = false;
            foreach (var recipient in BookingEmail.Recipients(owner, booking.Contact))
            {
                var message = build(booking, recipient, options.Value.FrontendBaseUrl);
                // One failed address must not stop the other one; neither address is logged.
                var sent = message is not null && await sender.SendAsync(message, ct);
                if (!sent) logger.LogWarning("Booking {Kind} email for booking {BookingId} was not sent", kind, bookingId);
                if (ReferenceEquals(recipient, owner)) ownerSent = sent;
            }
            return ownerSent;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The order is already committed; failing the request now would make the customer retry and double-book.
            logger.LogError(ex, "Booking {Kind} email for booking {BookingId} failed", kind, bookingId);
            return false;
        }
    }

    private async Task<BookingDetailDto?> LoadAsync(ulong bookingId, CancellationToken ct)
    {
        var row = await repository.FindDetailAsync(bookingId, ct);
        return row is null ? null : BookingMapper.ToDetail(row, false, false, includeCustomer: true);
    }
}
