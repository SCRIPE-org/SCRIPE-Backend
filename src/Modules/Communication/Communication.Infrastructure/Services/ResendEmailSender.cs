using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Communication.Infrastructure.Settings;
using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Application.Settings;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Communication.Infrastructure.Services;

/// <summary>
/// Resend HTTPS API email sender implementation.
/// Communicates over Port 443 (HTTPS), completely bypassing raw SMTP firewall restrictions.
/// </summary>
public sealed class ResendEmailSender : IEmailSender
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

    /// <summary>
    /// Initializes a new instance of <see cref="ResendEmailSender"/>.
    /// </summary>
    /// <param name="httpClient">HTTP client configured for the Resend API.</param>
    /// <param name="settings">Email transport and sender profile configuration.</param>
    /// <param name="tenancySettings">Platform tenancy configuration for email branding assets.</param>
    /// <param name="templateService">Transactional email template renderer.</param>
    /// <param name="logger">Structured logger instance.</param>
    /// <param name="hostEnvironment">Optional host environment used to gate development-only fallbacks.</param>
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
        _isDevelopment =
            (hostEnvironment?.IsDevelopment() ?? false)
            || string.Equals(_settings.Mode, "Dev", StringComparison.OrdinalIgnoreCase);

        // Fail closed at startup in non-development production mode if Resend is active without a valid API key.
        if (
            !_isDevelopment
            && string.Equals(_settings.Mode, "Prod", StringComparison.OrdinalIgnoreCase)
            && IsMissingOrPlaceholderApiKey(_apiKey)
        )
        {
            throw new InvalidOperationException(
                "Email:Resend:ApiKey is required when Email:Provider is \"Resend\". "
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

    /// <summary>
    /// Resolves the effective Resend API key from <see cref="EmailSettings.Resend"/> or legacy <see cref="EmailSettings.Pass"/>.
    /// </summary>
    public static string? ResolveApiKey(EmailSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (!string.IsNullOrWhiteSpace(settings.Resend.ApiKey))
        {
            return settings.Resend.ApiKey.Trim();
        }

        if (
            settings.Pass?.TrimStart().StartsWith("re_", StringComparison.OrdinalIgnoreCase) == true
        )
        {
            return settings.Pass.Trim();
        }

        return null;
    }

    /// <summary>
    /// Returns true when the supplied Resend API key is missing, empty, or an obvious template placeholder.
    /// </summary>
    public static bool IsMissingOrPlaceholderApiKey(string? apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return true;
        }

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

    /// <summary>
    /// Sends an HTML email to a single recipient via the Resend HTTPS API.
    /// </summary>
    /// <param name="recipient">Primary recipient email address.</param>
    /// <param name="subject">Email subject header (CR/LF sanitized).</param>
    /// <param name="body">HTML email body content.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task representing the asynchronous send operation.</returns>
    public async Task SendEmailAsync(
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default
    )
    {
        await SendEmailAsync(recipient, subject, body, null, null, null, cancellationToken);
    }

    /// <summary>
    /// Sends an HTML email via the Resend HTTPS API with optional CC, BCC, and attachments,
    /// sanitizing all header, subject, display-name, and recipient fields against CR/LF injection.
    /// </summary>
    /// <param name="recipient">Primary recipient email address.</param>
    /// <param name="subject">Email subject header.</param>
    /// <param name="body">HTML email body content.</param>
    /// <param name="cc">Optional CC recipient addresses.</param>
    /// <param name="bcc">Optional BCC recipient addresses.</param>
    /// <param name="attachments">Optional binary file attachments.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task representing the asynchronous send operation.</returns>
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
        await SendEmailInternalAsync(
            recipient,
            subject,
            body,
            cc,
            bcc,
            attachments,
            devVerificationCode: null,
            cancellationToken
        );
    }

    private async Task SendEmailInternalAsync(
        string recipient,
        string subject,
        string body,
        IEnumerable<string>? cc,
        IEnumerable<string>? bcc,
        IEnumerable<EmailAttachment>? attachments,
        string? devVerificationCode,
        CancellationToken cancellationToken
    )
    {
        var safeRecipient = EmailHeaderSanitizer.SanitizeAddress(recipient);
        var safeSubject = EmailHeaderSanitizer.Sanitize(subject);
        var safeDevCode =
            _isDevelopment && !string.IsNullOrWhiteSpace(devVerificationCode)
                ? EmailHeaderSanitizer.Sanitize(devVerificationCode)
                : null;
        if (string.IsNullOrWhiteSpace(safeDevCode))
        {
            safeDevCode = null;
        }

        if (IsMissingOrPlaceholderApiKey(_apiKey))
        {
            RecordEmailTelemetry("unconfigured", HttpStatusCode.Unauthorized, isTransient: false);
            if (_isDevelopment)
            {
                LogDevFallbackUnconfigured(safeRecipient, safeSubject, safeDevCode);
                return;
            }

            _logger.LogError(
                "Resend API key is missing or uses a placeholder value; email to {Recipient} (Role: {Role}) cannot be dispatched.",
                safeRecipient,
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
        var fromName = EmailHeaderSanitizer.Sanitize(rawFromName);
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
                    Filename = a.FileName,
                    Content = Convert.ToBase64String(a.Content),
                    ContentType = a.ContentType,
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

        try
        {
            using var response = await _httpClient.SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                var statusCode = response.StatusCode;
                var isAuthOrConfigRejection =
                    statusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden;
                var isTransient =
                    statusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests
                    || (int)statusCode >= 500;

                var safeErrorBody = EmailHeaderSanitizer.Sanitize(errorBody);
                _logger.LogError(
                    "Resend API rejected email to {Recipient} (Role: {Role}) with status {StatusCode} ({StatusInt}): {ErrorDetails}",
                    safeRecipient,
                    _role,
                    statusCode,
                    (int)statusCode,
                    safeErrorBody
                );

                RecordEmailTelemetry("rejected", statusCode, isTransient);

                if (_isDevelopment)
                {
                    LogDevFallbackRejected(statusCode, safeRecipient, safeSubject, safeDevCode);
                    return;
                }

                var errorMessage =
                    $"Resend API rejected email with status {(int)statusCode} ({statusCode}).";
                if (isTransient)
                {
                    throw new EmailDeliveryException(
                        provider: "Resend",
                        message: errorMessage,
                        statusCode: statusCode,
                        isTransient: true,
                        isConfigurationError: false,
                        providerErrorBody: errorBody
                    );
                }

                throw new PermanentEmailDeliveryException(
                    provider: "Resend",
                    message: errorMessage,
                    statusCode: statusCode,
                    isConfigurationError: isAuthOrConfigRejection,
                    providerErrorBody: errorBody
                );
            }

            RecordEmailTelemetry("sent", response.StatusCode, isTransient: false);
            _logger.LogInformation(
                "Email dispatched via Resend to {Recipient} (Role: {Role})",
                safeRecipient,
                _role
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (EmailDeliveryException)
        {
            throw;
        }
        catch (Exception ex)
            when (ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            var statusCode = (ex as HttpRequestException)?.StatusCode;
            RecordEmailTelemetry("transport_error", statusCode, isTransient: true);

            if (_isDevelopment)
            {
                LogDevFallbackTransportFailure(ex, safeRecipient, safeSubject, safeDevCode);
                return;
            }

            _logger.LogError(
                ex,
                "Failed to send email via Resend to {Recipient} (Role: {Role}): {Reason}",
                safeRecipient,
                _role,
                EmailHeaderSanitizer.Sanitize(ex.Message)
            );

            throw new EmailDeliveryException(
                provider: "Resend",
                message: $"Failed to reach Resend API: {ex.Message}",
                statusCode: statusCode,
                isTransient: true,
                isConfigurationError: false,
                innerException: ex
            );
        }
    }

    private void LogDevFallbackUnconfigured(
        string safeRecipient,
        string safeSubject,
        string? safeDevCode
    )
    {
        if (safeDevCode is not null)
        {
            _logger.LogWarning(
                "[DEV EMAIL FALLBACK] Resend API key is missing or placeholder in Development. "
                    + "Logging email locally without calling Resend API -> To: {Recipient} | Subject: {Subject} | Role: {Role} | Verification Code: {Code}",
                safeRecipient,
                safeSubject,
                _role,
                safeDevCode
            );
            return;
        }

        _logger.LogWarning(
            "[DEV EMAIL FALLBACK] Resend API key is missing or placeholder in Development. "
                + "Logging email locally without calling Resend API -> To: {Recipient} | Subject: {Subject} | Role: {Role}",
            safeRecipient,
            safeSubject,
            _role
        );
    }

    private void LogDevFallbackRejected(
        HttpStatusCode statusCode,
        string safeRecipient,
        string safeSubject,
        string? safeDevCode
    )
    {
        if (safeDevCode is not null)
        {
            _logger.LogWarning(
                "[DEV EMAIL FALLBACK] Resend API returned {StatusCode} in Development; "
                    + "falling back locally instead of throwing unhandled exception -> To: {Recipient} | Subject: {Subject} | Role: {Role} | Verification Code: {Code}",
                statusCode,
                safeRecipient,
                safeSubject,
                _role,
                safeDevCode
            );
            return;
        }

        _logger.LogWarning(
            "[DEV EMAIL FALLBACK] Resend API returned {StatusCode} in Development; "
                + "falling back locally instead of throwing unhandled exception -> To: {Recipient} | Subject: {Subject} | Role: {Role}",
            statusCode,
            safeRecipient,
            safeSubject,
            _role
        );
    }

    private void LogDevFallbackTransportFailure(
        Exception ex,
        string safeRecipient,
        string safeSubject,
        string? safeDevCode
    )
    {
        if (safeDevCode is not null)
        {
            _logger.LogWarning(
                ex,
                "[DEV EMAIL FALLBACK] Transport failure reaching Resend in Development; "
                    + "falling back locally -> To: {Recipient} | Subject: {Subject} | Role: {Role} | Verification Code: {Code}",
                safeRecipient,
                safeSubject,
                _role,
                safeDevCode
            );
            return;
        }

        _logger.LogWarning(
            ex,
            "[DEV EMAIL FALLBACK] Transport failure reaching Resend in Development; "
                + "falling back locally -> To: {Recipient} | Subject: {Subject} | Role: {Role}",
            safeRecipient,
            safeSubject,
            _role
        );
    }

    private void RecordEmailTelemetry(string outcome, HttpStatusCode? statusCode, bool isTransient)
    {
        var activity = Activity.Current;
        if (activity is null)
        {
            return;
        }

        activity.SetTag("email.provider", "Resend");
        activity.SetTag("email.role", _role.ToString());
        activity.SetTag("email.outcome", outcome);
        activity.SetTag("email.transient", isTransient);
        if (statusCode.HasValue)
        {
            activity.SetTag("email.http_status_code", (int)statusCode.Value);
        }
    }

    /// <summary>
    /// Renders and dispatches a named transactional email template via Resend, propagating a
    /// sanitized verification code for development fallback logging only when running in Development.
    /// </summary>
    /// <param name="recipient">Primary recipient email address.</param>
    /// <param name="templateName">Registered email template identifier.</param>
    /// <param name="templateData">Key-value template placeholders.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task representing the asynchronous send operation.</returns>
    public async Task SendTemplatedEmailAsync(
        string recipient,
        string templateName,
        IDictionary<string, string> templateData,
        CancellationToken cancellationToken = default
    )
    {
        var (subject, htmlBody, _) = _templateService.Render(templateName, templateData, _logoUrl);
        string? devVerificationCode = null;
        if (
            _isDevelopment
            && templateData.TryGetValue("Code", out var rawCode)
            && !string.IsNullOrWhiteSpace(rawCode)
        )
        {
            var sanitized = EmailHeaderSanitizer.Sanitize(rawCode);
            if (!string.IsNullOrWhiteSpace(sanitized))
            {
                devVerificationCode = sanitized;
            }
        }

        await SendEmailInternalAsync(
            recipient,
            subject,
            htmlBody,
            cc: null,
            bcc: null,
            attachments: null,
            devVerificationCode: devVerificationCode,
            cancellationToken: cancellationToken
        );
    }
}

/// <summary>
/// Data Transfer Object for Resend API send email requests.
/// </summary>
internal sealed class ResendSendRequestDto
{
    [JsonPropertyName("from")]
    public string From { get; set; } = null!;

    [JsonPropertyName("to")]
    public List<string> To { get; set; } = new();

    [JsonPropertyName("subject")]
    public string Subject { get; set; } = null!;

    [JsonPropertyName("html")]
    public string Html { get; set; } = null!;

    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("cc")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Cc { get; set; }

    [JsonPropertyName("bcc")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Bcc { get; set; }

    [JsonPropertyName("attachments")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ResendAttachmentDto>? Attachments { get; set; }

    [JsonPropertyName("headers")]
    public Dictionary<string, string> Headers { get; set; } = new();
}

/// <summary>
/// Data Transfer Object for Resend email attachments.
/// </summary>
internal sealed class ResendAttachmentDto
{
    [JsonPropertyName("filename")]
    public string Filename { get; set; } = null!;

    [JsonPropertyName("content")]
    public string Content { get; set; } = null!;

    [JsonPropertyName("content_type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ContentType { get; set; }
}
