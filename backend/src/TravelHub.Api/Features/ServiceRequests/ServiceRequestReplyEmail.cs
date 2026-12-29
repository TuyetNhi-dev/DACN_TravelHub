using System.Text.Encodings.Web;
using TravelHub.Api.Common.Email;
using TravelHub.Api.Features.Assistant;

namespace TravelHub.Api.Features.ServiceRequests;

/// <summary>A staff reply sent to the customer, as plain text and as HTML with the message encoded (never markup).
/// </summary>
public static class ServiceRequestReplyEmail
{
    /// <summary>Frontend page of one request under "Yêu cầu của tôi".</summary>
    public const string MyRequestsPath = "/yeu-cau-cua-toi";

    public static EmailMessage Build(ReplyRecipient recipient, string requestId, string body, string frontendBaseUrl)
    {
        var page = $"{frontendBaseUrl.TrimEnd('/')}{MyRequestsPath}/{requestId}";
        // Guests have no page to reply on (no link token in this version): they call the hotline instead.
        var replyHint = recipient.HasAccount
            ? $"Xem lịch sử và trả lời tại: {page}"
            : $"Để trao đổi thêm, vui lòng gọi hotline {AssistantRules.Hotline} ({AssistantRules.HotlineHours}) "
              + $"và đọc mã yêu cầu {recipient.Code}.";
        var text = $"""
            Xin chào {recipient.FullName},

            SàiHành trả lời yêu cầu tư vấn {recipient.Code} của bạn:

            {body}

            {replyHint}

            SàiHành
            """;
        var subject = $"[{recipient.Code}] SàiHành trả lời yêu cầu tư vấn của bạn";
        return new EmailMessage(recipient.Email!, recipient.FullName, subject,
            Html(recipient, body, replyHint, recipient.HasAccount ? page : null), text);
    }

    private static string Html(ReplyRecipient recipient, string body, string replyHint, string? page)
    {
        static string E(string value) => HtmlEncoder.Default.Encode(value);
        var message = E(body).Replace("&#xA;", "<br>");
        var hint = page is null
            ? E(replyHint)
            : $"""Xem lịch sử và trả lời tại <a href="{E(page)}" style="color:#0079ad">{E(page)}</a>""";
        return $"""
            <!doctype html>
            <html lang="vi"><body style="margin:0;padding:24px;background:#f5f9fa;
              font-family:Arial,sans-serif;color:#142f3d">
            <table role="presentation" width="100%" style="max-width:560px;margin:0 auto;background:#ffffff;
              border-radius:16px;border:1px solid #dce8ec"><tr><td style="padding:32px">
            <p style="margin:0 0 4px;font-size:22px;font-weight:800;color:#bd267e">SàiHành</p>
            <h1 style="margin:16px 0 8px;font-size:20px">Trả lời yêu cầu {E(recipient.Code)}</h1>
            <p style="line-height:1.6">Xin chào {E(recipient.FullName)},</p>
            <p style="margin:16px 0;padding:16px;border-radius:12px;background:#f5f9fa;line-height:1.6">{message}</p>
            <p style="font-size:13px;color:#586f7a;line-height:1.6">{hint}</p>
            </td></tr></table></body></html>
            """;
    }
}
