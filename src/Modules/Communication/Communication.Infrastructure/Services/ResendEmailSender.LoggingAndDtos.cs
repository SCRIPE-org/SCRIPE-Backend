using System.Diagnostics;
using System.Net;
using System.Text.Json.Serialization;
using Core.Application.Emails;
using Microsoft.Extensions.Logging;

namespace Communication.Infrastructure.Services;

/// <summary>
/// HTTP transport dispatch, PII-masked logging helpers, telemetry, and JSON wire DTOs for <see cref="ResendEmailSender"/>.
/// </summary>
public sealed partial class ResendEmailSender
{
    private async Task DispatchResendRequestAsync(
        HttpRequestMessage request,
        string maskedRecipient,
        string safeSubject,
        bool hasRedactedCredential,
        CancellationToken cancellationToken
    )
    {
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
                    maskedRecipient,
                    _role,
                    statusCode,
                    (int)statusCode,
                    safeErrorBody
                );

                RecordEmailTelemetry("rejected", statusCode, isTransient);

                if (_isDevelopment)
                {
                    LogDevFallbackRejected(
                        statusCode,
                        maskedRecipient,
                        safeSubject,
                        hasRedactedCredential
                    );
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
                maskedRecipient,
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
                LogDevFallbackTransportFailure(
                    ex,
                    maskedRecipient,
                    safeSubject,
                    hasRedactedCredential
                );
                return;
            }

            _logger.LogError(
                ex,
                "Failed to send email via Resend to {Recipient} (Role: {Role}): {Reason}",
                maskedRecipient,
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
        string maskedRecipient,
        string safeSubject,
        bool hasRedactedCredential
    )
    {
        if (hasRedactedCredential)
        {
            _logger.LogWarning(
                "[DEV EMAIL FALLBACK] Resend API key is missing or placeholder in Development. "
                    + "Logging email locally without calling Resend API -> To: {Recipient} | Subject: {Subject} | Role: {Role} | Credential: [REDACTED]",
                maskedRecipient,
                safeSubject,
                _role
            );
            return;
        }

        _logger.LogWarning(
            "[DEV EMAIL FALLBACK] Resend API key is missing or placeholder in Development. "
                + "Logging email locally without calling Resend API -> To: {Recipient} | Subject: {Subject} | Role: {Role}",
            maskedRecipient,
            safeSubject,
            _role
        );
    }

    private void LogDevFallbackRejected(
        HttpStatusCode statusCode,
        string maskedRecipient,
        string safeSubject,
        bool hasRedactedCredential
    )
    {
        if (hasRedactedCredential)
        {
            _logger.LogWarning(
                "[DEV EMAIL FALLBACK] Resend API returned {StatusCode} in Development; "
                    + "falling back locally instead of throwing unhandled exception -> To: {Recipient} | Subject: {Subject} | Role: {Role} | Credential: [REDACTED]",
                statusCode,
                maskedRecipient,
                safeSubject,
                _role
            );
            return;
        }

        _logger.LogWarning(
            "[DEV EMAIL FALLBACK] Resend API returned {StatusCode} in Development; "
                + "falling back locally instead of throwing unhandled exception -> To: {Recipient} | Subject: {Subject} | Role: {Role}",
            statusCode,
            maskedRecipient,
            safeSubject,
            _role
        );
    }

    private void LogDevFallbackTransportFailure(
        Exception ex,
        string maskedRecipient,
        string safeSubject,
        bool hasRedactedCredential
    )
    {
        if (hasRedactedCredential)
        {
            _logger.LogWarning(
                ex,
                "[DEV EMAIL FALLBACK] Transport failure reaching Resend in Development; "
                    + "falling back locally -> To: {Recipient} | Subject: {Subject} | Role: {Role} | Credential: [REDACTED]",
                maskedRecipient,
                safeSubject,
                _role
            );
            return;
        }

        _logger.LogWarning(
            ex,
            "[DEV EMAIL FALLBACK] Transport failure reaching Resend in Development; "
                + "falling back locally -> To: {Recipient} | Subject: {Subject} | Role: {Role}",
            maskedRecipient,
            safeSubject,
            _role
        );
    }

    private void RecordEmailTelemetry(string outcome, HttpStatusCode? statusCode, bool isTransient)
    {
        var activity = Activity.Current;
        if (activity is null)
            return;

        activity.SetTag("email.provider", "Resend");
        activity.SetTag("email.role", _role.ToString());
        activity.SetTag("email.outcome", outcome);
        activity.SetTag("email.transient", isTransient);
        if (statusCode.HasValue)
        {
            activity.SetTag("email.http_status_code", (int)statusCode.Value);
        }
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
