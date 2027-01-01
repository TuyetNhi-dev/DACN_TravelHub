using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using TravelHub.Api.Configuration;

namespace TravelHub.Api.Common.Email;

public sealed record EmailMessage(string ToAddress, string ToName, string Subject, string HtmlBody, string TextBody);

public interface IEmailSender
{
    /// <summary>Returns false when the message could not be handed to the mail server.</summary>
    Task<bool> SendAsync(EmailMessage message, CancellationToken ct);
}

/// <summary>Sends mail over SMTP with STARTTLS. Failures are logged without addresses or credentials.</summary>
public sealed partial class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private const int TimeoutMilliseconds = 20_000;

    /// <summary>Reserved for testing and documentation (RFC 2606, RFC 6761): no real mailbox can exist there.</summary>
    private static readonly string[] ReservedSuffixes = [".example", ".test", ".invalid", ".localhost"];

    /// <summary>True for an address whose domain is, or ends in, a reserved top-level name (demo@saihanh.example).
    /// </summary>
    public static bool IsReservedDomain(string address)
    {
        var at = address.LastIndexOf('@');
        if (at < 0) return false;
        var domain = "." + address[(at + 1)..].Trim().TrimEnd('.').ToLowerInvariant();
        return ReservedSuffixes.Any(domain.EndsWith);
    }

    public async Task<bool> SendAsync(EmailMessage message, CancellationToken ct)
    {
        // Demo and test accounts use reserved domains: nothing could receive the mail, so the business flow goes on
        // as if it were sent (status "sent") instead of waiting on an SMTP bounce. The address is never logged.
        if (IsReservedDomain(message.ToAddress))
        {
            logger.LogInformation("Email skipped: reserved test domain (bỏ qua gửi tới tên miền thử nghiệm).");
            return true;
        }
        var settings = options.Value;
        if (!settings.IsConfigured)
        {
            logger.LogWarning("Email is not configured (section Email); message was not sent.");
            return false;
        }
        using var mail = BuildMail(settings, message);
        using var client = new SmtpClient(settings.Host, settings.Port)
        {
            EnableSsl = true,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Credentials = new NetworkCredential(settings.Username, settings.Password),
            Timeout = TimeoutMilliseconds,
        };
        try
        {
            await client.SendMailAsync(mail, ct);
            return true;
        }
        catch (SmtpException ex)
        {
            // The server reply (e.g. "535 5.7.8 Username and Password not accepted") is what explains the failure.
            // It never contains the password; any email address in it is masked before logging.
            logger.LogWarning(
                "SMTP send failed. Status={SmtpStatus}, Server={ServerReply}, Cause={Cause}: {CauseReply}", ex.StatusCode, MaskEmails(ex.Message), ex.InnerException?.GetType().Name,
                MaskEmails(ex.InnerException?.Message));
            return false;
        }
    }

    private static string? MaskEmails(string? text) =>
        text is null ? null : EmailPattern().Replace(text, "***@***");

    [System.Text.RegularExpressions.GeneratedRegex(@"[\w.+-]+@[\w-]+(\.[\w-]+)+")]
    private static partial System.Text.RegularExpressions.Regex EmailPattern();

    private static MailMessage BuildMail(EmailOptions settings, EmailMessage message)
    {
        var mail = new MailMessage
        {
            From = new MailAddress(settings.Sender, settings.FromName),
            Subject = message.Subject,
            Body = message.TextBody,
            IsBodyHtml = false,
        };
        mail.To.Add(new MailAddress(message.ToAddress, message.ToName));
        mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.HtmlBody, null, "text/html"));
        return mail;
    }
}
