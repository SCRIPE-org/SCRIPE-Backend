namespace Core.Application.Abstractions;

/// <summary>
/// Provides HTTP context information for audit logging.
/// Abstracted to avoid direct dependency on ASP.NET Core in Application layer.
/// </summary>
public interface IHttpContextInfo
{
    /// <summary>
    /// Client IP address
    /// </summary>
    string? IpAddress { get; }

    /// <summary>
    /// User agent header
    /// </summary>
    string? UserAgent { get; }

    /// <summary>
    /// Correlation ID from request headers or generated
    /// </summary>
    string? CorrelationId { get; }

    /// <summary>
    /// Current request path
    /// </summary>
    string? RequestPath { get; }

    /// <summary>
    /// Current HTTP method
    /// </summary>
    string? HttpMethod { get; }
}
