using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Communication.Infrastructure.Settings;
using Core.Application.Abstractions;
using Core.Application.Emails;
using Core.Application.Settings;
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

    public ResendEmailSender(
        HttpClient httpClient,
        IOptions<EmailSettings> settings,
        IOptions<TenancySettings> tenancySettings,
        IScripeEmailTemplateService templateService,
        ILogger<ResendEmailSender> logger
    )
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _templateService = templateService;
        _logger = logger;
        _logoUrl = ScripeEmailTheme.LogoUrl(tenancySettings.Value.FrontendBaseUrl);
        _fromOverride = null;
        _role = EmailSenderRole.Default;

        _apiKey = !string.IsNullOrWhiteSpace(_settings.Resend.ApiKey)
            ? _settings.Resend.ApiKey
            : (
                _settings.Pass?.StartsWith("re_", StringComparison.OrdinalIgnoreCase) == true
                    ? _settings.Pass
                    : null
            );

        // Fail closed at startup if Resend provider is active without an API key
        if (
            string.Equals(_settings.Mode, "Prod", StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrWhiteSpace(_apiKey)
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
        string? apiKey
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
            _apiKey
        );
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
        var (fromEmail, fromName) = _fromOverride ?? (_settings.FromEmail, _settings.FromName);
        var formattedFrom = string.IsNullOrWhiteSpace(fromName)
            ? fromEmail
            : $"{fromName} <{fromEmail}>";

        var payload = new ResendSendRequestDto
        {
            From = formattedFrom,
            To = [recipient],
            Subject = subject,
            Html = body,
            Text = _templateService.BuildPlainTextAlternative(body),
        };

        if (cc != null)
        {
            var validCc = cc.Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c.Trim())
                .ToList();
            if (validCc.Count > 0)
                payload.Cc = validCc;
        }

        if (bcc != null)
        {
            var validBcc = bcc.Where(b => !string.IsNullOrWhiteSpace(b))
                .Select(b => b.Trim())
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
            var response = await _httpClient.SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError(
                    "Resend API rejected email to {Recipient} with status {StatusCode}: {ErrorDetails}",
                    recipient,
                    response.StatusCode,
                    errorBody
                );
                response.EnsureSuccessStatusCode();
            }

            _logger.LogInformation(
                "Email dispatched via Resend to {Recipient} (Role: {Role})",
                recipient,
                _role
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(
                "Failed to send email via Resend to {Recipient}: {Reason}",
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
