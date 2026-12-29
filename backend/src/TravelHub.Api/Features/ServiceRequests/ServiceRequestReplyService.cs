using Microsoft.Extensions.Options;
using TravelHub.Api.Common.Email;
using TravelHub.Api.Common.Errors;
using TravelHub.Api.Common.Http;
using TravelHub.Api.Common.Time;
using TravelHub.Api.Configuration;
using TravelHub.Api.Features.Admin.Access;
using TravelHub.Api.Features.Admin.Audit;
using TravelHub.Api.Features.Auth;

namespace TravelHub.Api.Features.ServiceRequests;

/// <summary>
/// "Trả lời khách": staff write (an AI draft only fills the box, a person sends), the message is saved and logged
/// first, then emailed. A failed email never loses the message: it is marked failed and can be sent again.
/// Same national queue and access rule as <see cref="AdminServiceRequestService"/> (decision 003, Q3).
/// </summary>
public sealed class ServiceRequestReplyService(AdminServiceRequestService requests, AdminAccessService accessService,
    ServiceRequestMessageRepository messages, IEmailSender sender, IOptions<EmailOptions> email, VietnamClock clock,
    ILogger<ServiceRequestReplyService> logger)
{
    private const string NotFoundMessage = "Không tìm thấy yêu cầu tư vấn.";
    private const string NothingToResend = "Không có email lỗi nào của tin này cần gửi lại.";

    /// <summary>The detail page: opening it reads every customer message (clears "Khách trả lời mới").</summary>
    public async Task<ServiceRequestDetailDto> OpenAsync(Account account, string rawId, CancellationToken ct)
    {
        var detail = await requests.GetAsync(account, rawId, ct);
        if (detail.Summary.UnreadCustomerMessages == 0) return detail;
        await messages.MarkReadAsync(ResourceId.Parse(rawId, "id"), MessageSender.Customer, clock.UtcNow, ct);
        return await requests.GetAsync(account, rawId, ct);
    }

    public async Task<ServiceRequestDetailDto> ReplyAsync(Account account, string rawId,
        SendServiceRequestMessageRequest request, CancellationToken ct)
    {
        var access = await accessService.RequireAsync(account, ct);
        var id = ResourceId.Parse(rawId, "id");
        var body = ServiceRequestValidator.Message(request.Message);
        // The text itself stays in service_request_messages; the log only says a reply was sent.
        var audit = await AuditAsync(access, AuditActions.RequestReply, id, $"Trả lời khách yêu cầu #{id}", ct);
        var messageId = await messages.AddStaffReplyAsync(id, access.UserId, body, clock.UtcNow, audit, ct)
            ?? throw ApiException.NotFound(NotFoundMessage);
        await messages.SetEmailStatusAsync(messageId, await DeliverAsync(id, body, ct), null, ct);
        return await requests.GetAsync(account, rawId, ct);
    }

    /// <summary>"Gửi lại": only a staff message whose email failed; the attempt is logged either way.</summary>
    public async Task<ServiceRequestDetailDto> ResendAsync(Account account, string rawId, string rawMessageId,
        CancellationToken ct)
    {
        var access = await accessService.RequireAsync(account, ct);
        var id = ResourceId.Parse(rawId, "id");
        var messageId = ResourceId.Parse(rawMessageId, "messageId");
        var body = await messages.FailedReplyAsync(id, messageId, ct) ?? throw ApiException.NotFound(NothingToResend);
        var status = await DeliverAsync(id, body, ct);
        var audit = await AuditAsync(access, AuditActions.RequestReplyResend, id,
            $"Gửi lại email trả lời yêu cầu #{id}: {(status == MessageEmailStatus.Sent ? "đã gửi" : "chưa gửi được")}",
            ct);
        await messages.SetEmailStatusAsync(messageId, status, audit, ct);
        return await requests.GetAsync(account, rawId, ct);
    }

    /// <returns>The <see cref="MessageEmailStatus"/> to store; never throws for a mail failure.</returns>
    private async Task<string> DeliverAsync(ulong requestId, string body, CancellationToken ct)
    {
        var recipient = await messages.RecipientAsync(requestId, ct);
        if (recipient?.Email is null) return MessageEmailStatus.NoAddress;
        try
        {
            var mail = ServiceRequestReplyEmail.Build(recipient, ResourceId.Format(requestId), body,
                email.Value.FrontendBaseUrl);
            return await sender.SendAsync(mail, ct) ? MessageEmailStatus.Sent : MessageEmailStatus.Failed;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The message is already saved; staff see "Chưa gửi được email" and can resend. No address is logged.
            logger.LogError(ex, "Reply email for service request {RequestId} failed", requestId);
            return MessageEmailStatus.Failed;
        }
    }

    private Task<AuditEntry> AuditAsync(AdminAccess access, string action, ulong id, string summary,
        CancellationToken ct) => accessService.AuditAsync(access, action, AuditEntities.ServiceRequest,
        ResourceId.Format(id), null, summary, null, ct);
}
