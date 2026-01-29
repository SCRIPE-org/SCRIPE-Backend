using Identity.Domain.Enums;

namespace Identity.Application.Abstractions;

/// <summary>
/// External authentication (OAuth) service abstraction.
/// </summary>
public interface IExternalAuthService
{
    /// <summary>
    /// Validate an external provider token and extract user information.
    /// </summary>
    /// <param name="provider">Provider name (google, facebook, apple, microsoft).</param>
    /// <param name="token">Access token or ID token from provider.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>External user info if valid, null otherwise.</returns>
    Task<ExternalUserInfo?> ValidateTokenAsync(
        string provider,
        string token,
        CancellationToken cancellationToken = default
    );
}

/// <summary>
/// User information extracted from external provider.
/// </summary>
public sealed record ExternalUserInfo(
    string ProviderId,
    AuthProvider Provider,
    string? Email,
    bool EmailVerified,
    string? FirstName,
    string? LastName,
    string? ImageUrl
);
