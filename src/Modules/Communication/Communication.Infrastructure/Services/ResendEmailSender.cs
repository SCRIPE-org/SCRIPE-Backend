using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Communication.Infrastructure.Settings;
using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Application.Settings;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Communication.Infrastructure.Services;

/// <summary>
/// Resend HTTPS API email sender implementation with PII log masking, RFC-5322 display-name
/// sanitization, environment-strict dev fallback gating, and typed exception classification.
/// </summary>
public sealed partial class ResendEmailSender : IEmailSender
{
    private readonly HttpClient _httpClient;
    private readonly EmailSettings _settings;
    private readonly IScripeEmailTemplateService _templateService;
    private readonly ILogger<ResendEmailSender> _logger;
    private readonly string? _logoUrl;
    private readonly (string Email, string Name)? _fromOverride;
    private readonly EmailSenderRole _role;
    private readonly string? _apiKey;
    private readonly bool _isDevelopment;

    public ResendEmailSender(
        HttpClient httpClient,
        IOptions<EmailSettings> settings,
        IOptions<TenancySettings> tenancySettings,
        IScripeEmailTemplateService templateService,
        ILogger<ResendEmailSender> logger,
        IHostEnvironment? hostEnvironment = null
    )
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _templateService = templateService;
        _logger = logger;
        _logoUrl = ScripeEmailTheme.LogoUrl(tenancySettings.Value.FrontendBaseUrl);
        _fromOverride = null;
        _role = EmailSenderRole.Default;

        _apiKey = ResolveApiKey(_settings);
        // When hostEnvironment is known, trust only the real host environment (ignore Mode="Dev" in non-Dev).
        _isDevelopment = hostEnvironment is not null
            ? hostEnvironment.IsDevelopment()
            : string.Equals(_settings.Mode, "Dev", StringComparison.OrdinalIgnoreCase);

        if (!_isDevelopment && IsMissingOrPlaceholderApiKey(_apiKey))
        {
            throw new InvalidOperationException(
                "Email:Resend:ApiKey is required when Email:Provider is \"Resend\" outside Development. "
                    + "Set it via the Email__Resend__ApiKey environment variable (fail-closed)."
            );
        }
    }

    private ResendEmailSender(
        HttpClient httpClient,
        EmailSettings settings,
        IScripeEmailTemplateService templateService,
        string? logoUrl,
        ILogger<ResendEmailSender> logger,
        (string Email, string Name) fromOverride,
        EmailSenderRole role,
        string? apiKey,
        bool isDevelopment
    )
    {
        _httpClient = httpClient;
        _settings = settings;
        _templateService = templateService;
        _logoUrl = logoUrl;
        _logger = logger;
        _fromOverride = fromOverride;
        _role = role;
        _apiKey = apiKey;
        _isDevelopment = isDevelopment;
    }

    public static string? ResolveApiKey(EmailSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (!string.IsNullOrWhiteSpace(settings.Resend.ApiKey))
            return settings.Resend.ApiKey.Trim();

        if (
            settings.Pass?.TrimStart().StartsWith("re_", StringComparison.OrdinalIgnoreCase) == true
        )
            return settings.Pass.Trim();

        return null;
    }

    public static bool IsMissingOrPlaceholderApiKey(string? apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return true;

        var trimmed = apiKey.Trim();
        return trimmed.Length < 8
            || trimmed.StartsWith("re_YOUR_", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("change-this", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("placeholder", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("REPLACE_ME", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("re_xxx", StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public IEmailSender ForRole(EmailSenderRole role)
    {
        var roleName = role.ToString();
        var resolved = _settings.ResolveFrom(roleName);
        return new ResendEmailSender(
            _httpClient,
            _settings,
            _templateService,
            _logoUrl,
            _logger,
            resolved,
            role,
            _apiKey,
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
    public Task SendEmailAsync(
        string recipient,
        string subject,
        string body,
        IEnumerable<string>? cc,
        IEnumerable<string>? bcc,
        IEnumerable<EmailAttachment>? attachments = null,
        CancellationToken cancellationToken = default
    ) =>
        SendEmailInternalAsync(
            recipient,
            subject,
            body,
            cc,
            bcc,
            attachments,
            hasRedactedCredential: false,
            cancellationToken
        );

    private async Task SendEmailInternalAsync(
        string recipient,
        string subject,
        string body,
        IEnumerable<string>? cc,
        IEnumerable<string>? bcc,
        IEnumerable<EmailAttachment>? attachments,
        bool hasRedactedCredential,
        CancellationToken cancellationToken
    )
    {
        var safeRecipient = EmailHeaderSanitizer.SanitizeAddress(recipient);
        var maskedRecipient = LogPiiMasker.MaskEmail(safeRecipient);
        var safeSubject = EmailHeaderSanitizer.Sanitize(subject);

        if (IsMissingOrPlaceholderApiKey(_apiKey))
        {
            RecordEmailTelemetry("unconfigured", HttpStatusCode.Unauthorized, isTransient: false);
            if (_isDevelopment)
            {
                LogDevFallbackUnconfigured(maskedRecipient, safeSubject, hasRedactedCredential);
                return;
            }

            _logger.LogError(
                "Resend API key is missing or uses a placeholder value; email to {Recipient} (Role: {Role}) cannot be dispatched.",
                maskedRecipient,
                _role
            );
            throw new PermanentEmailDeliveryException(
                provider: "Resend",
                message: "Resend API key is missing or contains a placeholder value.",
                statusCode: HttpStatusCode.Unauthorized,
                isConfigurationError: true
            );
        }

        var (rawFromEmail, rawFromName) =
            _fromOverride ?? (_settings.FromEmail, _settings.FromName);
        var fromEmail = EmailHeaderSanitizer.SanitizeAddress(rawFromEmail);
        var fromName = EmailSecurityPolicies.SanitizeDisplayName(rawFromName);
        var formattedFrom = string.IsNullOrWhiteSpace(fromName)
            ? fromEmail
            : $"{fromName} <{fromEmail}>";

        var payload = new ResendSendRequestDto
        {
            From = formattedFrom,
            To = [safeRecipient],
            Subject = safeSubject,
            Html = body,
            Text = _templateService.BuildPlainTextAlternative(body),
        };

        if (cc != null)
        {
            var validCc = cc.Select(EmailHeaderSanitizer.SanitizeAddress)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .ToList();
            if (validCc.Count > 0)
                payload.Cc = validCc;
        }

        if (bcc != null)
        {
            var validBcc = bcc.Select(EmailHeaderSanitizer.SanitizeAddress)
                .Where(b => !string.IsNullOrWhiteSpace(b))
                .ToList();
            if (validBcc.Count > 0)
                payload.Bcc = validBcc;
        }

        if (attachments != null)
        {
            var attList = attachments
                .Select(a => new ResendAttachmentDto
                {
                    Filename = EmailSecurityPolicies.SanitizeAttachmentFileName(a.FileName),
                    Content = Convert.ToBase64String(a.Content),
                    ContentType = EmailSecurityPolicies.SanitizeContentType(a.ContentType),
                })
                .ToList();

            if (attList.Count > 0)
                payload.Attachments = attList;
        }

        payload.Headers["X-Mailer"] = "SCRIPE Platform v1.0";

        if (_role != EmailSenderRole.Auth && _role != EmailSenderRole.Billing)
        {
            payload.Headers["List-Unsubscribe"] =
                "<mailto:unsubscribe@mail.scripe.org?subject=unsubscribe>, <https://scripe.org/unsubscribe>";
            payload.Headers["List-Unsubscribe-Post"] = "List-Unsubscribe=One-Click";
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "/emails")
        {
            Content = JsonContent.Create(payload),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

        await DispatchResendRequestAsync(
            request,
            maskedRecipient,
            safeSubject,
            hasRedactedCredential,
            cancellationToken
        );
    }

    public async Task SendTemplatedEmailAsync(
        string recipient,
        string templateName,
        IDictionary<string, string> templateData,
        CancellationToken cancellationToken = default
    )
    {
        var (subject, htmlBody, _) = _templateService.Render(templateName, templateData, _logoUrl);
        var hasRedactedCredential = EmailSecurityPolicies.HasSensitiveTemplateData(templateData);

        await SendEmailInternalAsync(
            recipient,
            subject,
            htmlBody,
            cc: null,
            bcc: null,
            attachments: null,
            hasRedactedCredential: hasRedactedCredential,
            cancellationToken: cancellationToken
        );
    }
}
