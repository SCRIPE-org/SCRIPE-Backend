namespace Identity.Infrastructure.Services;

/// <summary>
/// Configuration options bound to the <c>Jwt</c> section for issuing and validating JWT bearer tokens.
/// </summary>
public class JwtOptions
{
    /// <summary>
    /// Configuration section name (<c>Jwt</c>).
    /// </summary>
    public const string SectionName = "Jwt";

    /// <summary>
    /// Symmetric signing key secret used for HMAC-SHA256 JWT signatures.
    /// </summary>
    public string Secret { get; set; } = string.Empty;

    /// <summary>
    /// Expected token issuer claim value (overridden from <c>Jwt:Issuer</c>).
    /// </summary>
    public string Issuer { get; set; } = "SCRIPE";

    /// <summary>
    /// Expected token audience claim value (overridden from <c>Jwt:Audience</c>).
    /// </summary>
    public string Audience { get; set; } = "SCRIPE";

    /// <summary>
    /// Access token lifetime in minutes (aligned with <c>Jwt:ExpiryMinutes</c> configuration).
    /// </summary>
    public int ExpiryMinutes { get; set; } = 30;

    /// <summary>
    /// Refresh token lifetime in days.
    /// </summary>
    public int RefreshExpiryDays { get; set; } = 7;
}
