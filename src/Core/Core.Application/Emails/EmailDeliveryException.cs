using System.Net;

namespace Core.Application.Emails;

/// <summary>
/// Typed domain/infrastructure exception representing a failed outbound email dispatch.
/// Distinguishes transient provider/network outages (eligible for background retry)
/// from permanent credential/configuration or payload rejections via <see cref="PermanentEmailDeliveryException"/>.
/// </summary>
public class EmailDeliveryException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EmailDeliveryException"/> class.
    /// </summary>
    public EmailDeliveryException(
        string provider,
        string message,
        HttpStatusCode? statusCode = null,
        bool isTransient = true,
        bool isConfigurationError = false,
        string? providerErrorBody = null,
        Exception? innerException = null
    )
        : base(message, innerException)
    {
        Provider = provider;
        StatusCode = statusCode;
        IsTransient = isTransient;
        IsConfigurationError = isConfigurationError;
        ProviderErrorBody = providerErrorBody;
    }

    /// <summary>Gets the email provider name (e.g. "Resend", "Smtp").</summary>
    public string Provider { get; }

    /// <summary>Gets the HTTP status code returned by the provider, if applicable.</summary>
    public HttpStatusCode? StatusCode { get; }

    /// <summary>Gets a value indicating whether the failure is transient and safe to retry.</summary>
    public bool IsTransient { get; }

    /// <summary>Gets a value indicating whether the provider rejected credentials or configuration.</summary>
    public bool IsConfigurationError { get; }

    /// <summary>Gets the raw response payload returned by the provider, if any.</summary>
    public string? ProviderErrorBody { get; }
}

/// <summary>
/// Non-transient outbound email failure (such as HTTP 401/403 API key/domain rejections
/// or HTTP 400/422 payload errors) that must not be endlessly retried by Hangfire.
/// </summary>
public sealed class PermanentEmailDeliveryException : EmailDeliveryException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PermanentEmailDeliveryException"/> class.
    /// </summary>
    public PermanentEmailDeliveryException(
        string provider,
        string message,
        HttpStatusCode? statusCode = null,
        bool isConfigurationError = false,
        string? providerErrorBody = null,
        Exception? innerException = null
    )
        : base(
            provider,
            message,
            statusCode,
            isTransient: false,
            isConfigurationError: isConfigurationError,
            providerErrorBody: providerErrorBody,
            innerException: innerException
        ) { }
}
