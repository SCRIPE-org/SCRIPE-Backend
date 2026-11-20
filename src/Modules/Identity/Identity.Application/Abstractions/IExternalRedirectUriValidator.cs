namespace Identity.Application.Abstractions;

/// <summary>
/// Validates post-login redirect / callback URIs against the platform and tenant origin allow-list
/// so a crafted <c>redirectUri</c> can never turn the SSO flow into an open redirect or code-exfiltration channel.
/// </summary>
public interface IExternalRedirectUriValidator
{
    /// <summary>
    /// Returns <c>true</c> only when <paramref name="redirectUri"/> is an absolute http(s) URI whose origin is the
    /// platform frontend, the API origin, a tenant sub-domain of the platform domain, a verified tenant custom domain,
    /// a configured CORS origin, or (Development only) <c>localhost</c> / <c>*.localhost</c>.
    /// </summary>
    Task<bool> IsAllowedAsync(string? redirectUri, CancellationToken ct = default);
}
