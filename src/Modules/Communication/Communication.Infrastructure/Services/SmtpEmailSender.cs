using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using Communication.Infrastructure.Settings;
using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Application.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Communication.Infrastructure.Services;

/// <summary>
/// SMTP email sender implementation.
/// Sends transactional emails via standard SMTP servers (Google Workspace, Brevo, Postmark, etc.).
/// </summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EmailSettings _settings;
    private readonly IScripeEmailTemplateService _templateService;
    private readonly ILogger<SmtpEmailSender> _logger;
    private readonly string? _logoUrl;
    private readonly (string Email, string Name)? _fromOverride;
    private readonly EmailSenderRole _role;

    public SmtpEmailSender(
        IOptions<EmailSettings> settings,
        IOptions<TenancySettings> tenancySettings,
        IScripeEmailTemplateService templateService,
        ILogger<SmtpEmailSender> logger
    )
    {
        _settings = settings.Value;
        _templateService = templateService;
        _logger = logger;
        _logoUrl = ScripeEmailTheme.LogoUrl(tenancySettings.Value.FrontendBaseUrl);
        _fromOverride = null;
        _role = EmailSenderRole.Default;

        // Fail closed at startup if SMTP provider is active without SSL in production
        if (
            string.Equals(_settings.Mode, "Prod", StringComparison.OrdinalIgnoreCase)
            && !_settings.EnableSsl
        )
        {
            throw new InvalidOperationException(
                "Email:EnableSsl must be true when Email:Mode is \"Prod\" and Provider is \"Smtp\". "
                    + "Sending SMTP credentials over an unencrypted connection in production is not permitted."
            );
        }
    }

    private SmtpEmailSender(
        EmailSettings settings,
        IScripeEmailTemplateService templateService,
        string? logoUrl,
        ILogger<SmtpEmailSender> logger,
        (string Email, string Name) fromOverride,
        EmailSenderRole role
    )
    {
        _settings = settings;
        _templateService = templateService;
        _logger = logger;
        _logoUrl = logoUrl;
        _fromOverride = fromOverride;
        _role = role;
    }

    /// <inheritdoc />
    public IEmailSender ForRole(EmailSenderRole role)
    {
        var roleName = role.ToString();
        var resolved = _settings.ResolveFrom(roleName);
        return new SmtpEmailSender(_settings, _templateService, _logoUrl, _logger, resolved, role);
    }

    public async Task SendEmailAsync(
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default
    )
    {
        await SendEmailAsync(recipient, subject, body, null, null, null, cancellationToken);
    }

    public async Task SendEmailAsync(
        string recipient,
        string subject,
        string body,
        IEnumerable<string>? cc,
        IEnumerable<string>? bcc,
        IEnumerable<EmailAttachment>? attachments = null,
        CancellationToken cancellationToken = default
    )
    {
        using var client = new SmtpClient(_settings.Host, _settings.Port)
        {
            EnableSsl = _settings.EnableSsl,
            Credentials = new NetworkCredential(_settings.User, _settings.Pass),
            // Bound timeout to 10 seconds to avoid blocking web workers when SMTP egress is unreachable
            Timeout = 10000,
        };

        var (fromEmail, fromName) = _fromOverride ?? (_settings.FromEmail, _settings.FromName);

        var message = new MailMessage
        {
            From = new MailAddress(fromEmail, fromName),
            Sender = new MailAddress(fromEmail),
            Subject = subject,
        };
        message.To.Add(recipient);

        if (cc != null)
        {
            foreach (var addr in cc)
            {
                if (!string.IsNullOrWhiteSpace(addr))
                    message.CC.Add(addr.Trim());
            }
        }

        if (bcc != null)
        {
            foreach (var addr in bcc)
            {
                if (!string.IsNullOrWhiteSpace(addr))
                    message.Bcc.Add(addr.Trim());
            }
        }

        if (attachments != null)
        {
            foreach (var att in attachments)
            {
                var stream = new MemoryStream(att.Content);
                message.Attachments.Add(new Attachment(stream, att.FileName, att.ContentType));
            }
        }

        var plainText = _templateService.BuildPlainTextAlternative(body);
        message.AlternateViews.Add(
            AlternateView.CreateAlternateViewFromString(
                plainText,
                Encoding.UTF8,
                MediaTypeNames.Text.Plain
            )
        );
        message.AlternateViews.Add(
            AlternateView.CreateAlternateViewFromString(
                body,
                Encoding.UTF8,
                MediaTypeNames.Text.Html
            )
        );

        var bodyByteCount = Encoding.UTF8.GetByteCount(body);
        if (bodyByteCount > 60_000)
        {
            _logger.LogWarning(
                "Email body for subject \"{Subject}\" is {ByteCount} bytes, exceeding the 60KB budget.",
                subject,
                bodyByteCount
            );
        }

        if (_role != EmailSenderRole.Auth && _role != EmailSenderRole.Billing)
        {
            message.Headers.Add(
                "List-Unsubscribe",
                "<mailto:unsubscribe@mail.scripe.org?subject=unsubscribe>, <https://scripe.org/unsubscribe>"
            );
            message.Headers.Add("List-Unsubscribe-Post", "List-Unsubscribe=One-Click");
        }
        message.Headers.Add("X-Mailer", "SCRIPE Platform v1.0");

        try
        {
            await client.SendMailAsync(message, cancellationToken);
            _logger.LogInformation(
                "Email sent via SMTP from {From} to {To} (CC: {CcCount}, Attachments: {AttCount})",
                fromEmail,
                recipient,
                message.CC.Count,
                message.Attachments.Count
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(
                "Failed to send email via SMTP to {Recipient}: {Reason}",
                recipient,
                ex.Message
            );
            throw;
        }
    }

    public async Task SendTemplatedEmailAsync(
        string recipient,
        string templateName,
        IDictionary<string, string> templateData,
        CancellationToken cancellationToken = default
    )
    {
        var (subject, htmlBody, _) = _templateService.Render(templateName, templateData, _logoUrl);
        await SendEmailAsync(recipient, subject, htmlBody, cancellationToken);
    }
}
