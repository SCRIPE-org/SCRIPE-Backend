namespace Identity.Application.Abstractions;

/// <summary>
/// Shared helper for computing access token expiration timestamps consistently when
/// an optional <see cref="ISessionIssuerService"/> is absent in unit tests.
/// </summary>
internal static class JwtExpiryHelper
{
    private const int DefaultAccessTokenMinutes = 60;

    /// <summary>
    /// Computes the UTC access-token expiration instant from <see cref="IJwtService.ExpiryMinutes"/>
    /// (falling back to the default 60 minutes only when an unconfigured test mock returns 0).
    /// </summary>
    public static DateTime ComputeAccessExpiresAtUtc(IJwtService jwtService, DateTime utcNow)
    {
        var minutes = jwtService.ExpiryMinutes > 0
            ? jwtService.ExpiryMinutes
            : DefaultAccessTokenMinutes;
        return new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), TimeSpan.Zero)
            .AddMinutes(minutes)
            .UtcDateTime;
    }
}
