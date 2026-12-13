using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Auth;
using TravelHub.Api.Features.Bookings;

namespace TravelHub.Api.Features.Admin.Bookings;

/// <param name="SentTo">The admin's own address: the customer never receives a test send.</param>
public sealed record ReminderPreviewResultDto(string SentTo);

/// <summary>
/// "Gửi nhắc thử" (ADMIN only): emails the departure reminder of one tour order to the admin who clicked, writes
/// audit_logs, and leaves the order untouched (reminder_sent_at is not set, so the real reminder still goes out).
/// </summary>
public sealed class ReminderPreviewService(AdminAccessService accessService, BookingRepository bookings,
    DepartureReminderRepository reminders, BookingEmailNotifier emails)
{
    private const string NotFound = "Không tìm thấy đơn đặt chỗ.";

    public async Task<ReminderPreviewResultDto> SendAsync(Account account, string rawId, CancellationToken ct)
    {
        var access = await accessService.RequireAdminAsync(account, ct);
        var bookingId = ResourceId.Parse(rawId, "id");
        var row = await bookings.FindDetailAsync(bookingId, ct) ?? throw ApiException.NotFound(NotFound);
        if (row.Summary.ServiceType != ServiceType.Tour)
            throw ApiException.Conflict("Chỉ đơn tour có email nhắc trước khởi hành.");
        var trip = await reminders.FindTripAsync(bookingId, ct) ?? throw ApiException.NotFound(NotFound);
        if (!await emails.SendReminderPreviewAsync(bookingId, trip, account.User.Email, account.User.FullName, ct))
            throw new ApiException(StatusCodes.Status503ServiceUnavailable,
                "Chưa gửi được email thử. Kiểm tra cấu hình email (docs/setup/email.md) rồi thử lại.");
        var audit = await accessService.AuditAsync(access, AuditActions.BookingReminderPreview, AuditEntities.Booking,
            ResourceId.Format(bookingId), row.SellingBranchId,
            $"Gửi thử email nhắc khởi hành của đơn {row.Summary.Code} tới email quản trị", null, ct);
        await reminders.WriteAuditAsync(audit, ct);
        return new ReminderPreviewResultDto(account.User.Email);
    }
}
