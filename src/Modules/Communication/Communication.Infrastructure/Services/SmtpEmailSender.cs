using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using Communication.Infrastructure.Settings;
using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Application.Settings;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Communication.Infrastructure.Services;

/// <summary>
/// SMTP email sender implementation with deterministic resource disposal,
/// header/attachment sanitization, SSL fail-closed enforcement, and typed exception mapping.
/// </summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EmailSettings _settings;
    private readonly IScripeEmailTemplateService _templateService;
    private readonly ILogger<SmtpEmailSender> _logger;
    private readonly string? _logoUrl;
    private readonly (string Email, string Name)? _fromOverride;
    private readonly EmailSenderRole _role;
    private readonly bool _isDevelopment;

    public SmtpEmailSender(
        IOptions<EmailSettings> settings,
        IOptions<TenancySettings> tenancySettings,
        IScripeEmailTemplateService templateService,
        ILogger<SmtpEmailSender> logger,
        IHostEnvironment? hostEnvironment = null
    )
    {
        _settings = settings.Value;
        _templateService = templateService;
        _logger = logger;
        _logoUrl = ScripeEmailTheme.LogoUrl(tenancySettings.Value.FrontendBaseUrl);
        _fromOverride = null;
        _role = EmailSenderRole.Default;
        _isDevelopment = hostEnvironment?.IsDevelopment() ?? false;

        var requiresSsl =
            string.Equals(_settings.Mode, "Prod", StringComparison.OrdinalIgnoreCase)
            || (hostEnvironment is not null && !_isDevelopment);

        if (requiresSsl && !_settings.EnableSsl)
        {
            throw new InvalidOperationException(
                "Email:EnableSsl must be true when Email:Provider is \"Smtp\" outside Development. "
                    + "Sending SMTP credentials over an unencrypted connection is not permitted."
            );
        }
    }

    private SmtpEmailSender(
        EmailSettings settings,
        IScripeEmailTemplateService templateService,
        string? logoUrl,
        ILogger<SmtpEmailSender> logger,
        (string Email, string Name) fromOverride,
        EmailSenderRole role,
        bool isDevelopment
    )
    {
        _settings = settings;
        _templateService = templateService;
        _logger = logger;
        _logoUrl = logoUrl;
        _fromOverride = fromOverride;
        _role = role;
        _isDevelopment = isDevelopment;
    }

    /// <inheritdoc />
    public IEmailSender ForRole(EmailSenderRole role)
    {
        var roleName = role.ToString();
        var resolved = _settings.ResolveFrom(roleName);
        return new SmtpEmailSender(
            _settings,
            _templateService,
            _logoUrl,
            _logger,
            resolved,
            role,
            _isDevelopment
        );
    }

    /// <inheritdoc />
    public Task SendEmailAsync(
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default
    ) => SendEmailAsync(recipient, subject, body, null, null, null, cancellationToken);

    /// <inheritdoc />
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
            Timeout = 10000,
        };

        var (rawFromEmail, rawFromName) = _fromOverride
            ?? (_settings.FromEmail, _settings.FromName);
        var fromEmail = EmailHeaderSanitizer.SanitizeAddress(rawFromEmail);
        var fromName = EmailSecurityPolicies.SanitizeDisplayName(rawFromName);
        var safeSubject = EmailHeaderSanitizer.Sanitize(subject);
        var safeRecipient = EmailHeaderSanitizer.SanitizeAddress(recipient);
        var maskedRecipient = LogPiiMasker.MaskEmail(safeRecipient);

        var attachmentStreams = new List<MemoryStream>();
        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(fromEmail, fromName),
                Sender = new MailAddress(fromEmail),
                Subject = safeSubject,
            };
            message.To.Add(safeRecipient);

            if (cc != null)
            {
                foreach (var addr in cc)
                {
                    var safeCc = EmailHeaderSanitizer.SanitizeAddress(addr);
                    if (!string.IsNullOrWhiteSpace(safeCc))
                        message.CC.Add(safeCc);
                }
            }

            if (bcc != null)
            {
                foreach (var addr in bcc)
                {
                    var safeBcc = EmailHeaderSanitizer.SanitizeAddress(addr);
                    if (!string.IsNullOrWhiteSpace(safeBcc))
                        message.Bcc.Add(safeBcc);
                }
            }

            if (attachments != null)
            {
                foreach (var att in attachments)
                {
                    var stream = new MemoryStream(att.Content, writable: false);
                    attachmentStreams.Add(stream);
                    var safeFileName = EmailSecurityPolicies.SanitizeAttachmentFileName(
                        att.FileName
                    );
                    var safeContentType = EmailSecurityPolicies.SanitizeContentType(
                        att.ContentType
                    );
                    message.Attachments.Add(new Attachment(stream, safeFileName, safeContentType));
                }
            }

            var plainText = _templateService.BuildPlainTextAlternative(body);
            using var plainView = AlternateView.CreateAlternateViewFromString(
                plainText,
                Encoding.UTF8,
                MediaTypeNames.Text.Plain
            );
            using var htmlView = AlternateView.CreateAlternateViewFromString(
                body,
                Encoding.UTF8,
                MediaTypeNames.Text.Html
            );
            message.AlternateViews.Add(plainView);
            message.AlternateViews.Add(htmlView);

            var bodyByteCount = Encoding.UTF8.GetByteCount(body);
            if (bodyByteCount > 60_000)
            {
                _logger.LogWarning(
                    "Email body for subject \"{Subject}\" is {ByteCount} bytes, exceeding the 60KB budget.",
                    safeSubject,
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

            await client.SendMailAsync(message, cancellationToken);
            _logger.LogInformation(
                "Email sent via SMTP from {From} to {To} (CC: {CcCount}, Attachments: {AttCount})",
                LogPiiMasker.MaskEmail(fromEmail),
                maskedRecipient,
                message.CC.Count,
                message.Attachments.Count
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (SmtpException ex)
        {
            var safeReason = EmailHeaderSanitizer.Sanitize(ex.Message);
            _logger.LogError(
                "Failed to send email via SMTP to {Recipient} ({StatusCode}): {Reason}",
                maskedRecipient,
                ex.StatusCode,
                safeReason
            );

            if (IsPermanentSmtpFailure(ex))
            {
                throw new PermanentEmailDeliveryException(
                    provider: "Smtp",
                    message: $"Permanent SMTP delivery failure ({ex.StatusCode}): {safeReason}",
                    statusCode: HttpStatusCode.BadRequest,
                    isConfigurationError: IsSmtpAuthOrConfigFailure(ex),
                    innerException: ex
                );
            }

            throw new EmailDeliveryException(
                provider: "Smtp",
                message: $"Transient SMTP delivery failure ({ex.StatusCode}): {safeReason}",
                statusCode: HttpStatusCode.ServiceUnavailable,
                isTransient: true,
                isConfigurationError: false,
                innerException: ex
            );
        }
        catch (Exception ex) when (ex is not EmailDeliveryException)
        {
            var safeReason = EmailHeaderSanitizer.Sanitize(ex.Message);
            _logger.LogError(
                "Failed to send email via SMTP to {Recipient}: {Reason}",
                maskedRecipient,
                safeReason
            );
            throw new EmailDeliveryException(
                provider: "Smtp",
                message: $"SMTP transport failure: {safeReason}",
                statusCode: HttpStatusCode.ServiceUnavailable,
                isTransient: true,
                isConfigurationError: false,
                innerException: ex
            );
        }
        finally
        {
            foreach (var stream in attachmentStreams)
            {
                stream.Dispose();
            }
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

    private static bool IsPermanentSmtpFailure(SmtpException ex) =>
        IsSmtpAuthOrConfigFailure(ex)
        || ex.StatusCode
            is SmtpStatusCode.MailboxUnavailable
                or SmtpStatusCode.UserNotLocalTryAlternatePath
                or SmtpStatusCode.MailboxNameNotAllowed
                or SmtpStatusCode.SyntaxError
                or SmtpStatusCode.CommandNotImplemented
                or SmtpStatusCode.CommandParameterNotImplemented
                or SmtpStatusCode.MustIssueStartTlsFirst;

    private static bool IsSmtpAuthOrConfigFailure(SmtpException ex) =>
        ex.StatusCode is SmtpStatusCode.MustIssueStartTlsFirst
        || ex.Message.Contains("5.7.", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("535", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("Authentication", StringComparison.OrdinalIgnoreCase);
}
