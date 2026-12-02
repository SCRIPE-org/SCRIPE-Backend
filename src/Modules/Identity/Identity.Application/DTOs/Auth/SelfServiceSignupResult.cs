namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Result of successful self-service tenant registration.
///
/// Mode = "active"  â†’ free edition: tenant + JWT issued immediately.
///   AccessToken, RefreshToken, ExpiresAt, TenantId, TenantCode, TenantName, RedirectUrl, UserProfile populated.
///   CheckoutUrl and SignupRef are null.
///
/// Mode = "checkout" â†’ trial/paid edition: Stripe Checkout session created.
///   CheckoutUrl (Stripe-hosted URL) and SignupRef (poll token) populated.
///   AccessToken, RefreshToken, ExpiresAt, UserProfile are null (no JWT yet).
/// </summary>
/// <param name="Mode">"active" (free) | "checkout" (trial/paid)</param>
/// <param name="AccessToken">Issued JWT access token, or null in checkout mode.</param>
/// <param name="RefreshToken">Issued refresh token, or null in checkout mode.</param>
/// <param name="ExpiresAt">UTC expiration timestamp.</param>
/// <param name="TenantId">Encrypted tenant ID</param>
/// <param name="TenantCode">Short tenant code identifier.</param>
/// <param name="TenantName">Display name of the tenant.</param>
/// <param name="RedirectUrl">Redirect URL after signup — defaults to "/" (root/hub page)</param>
/// <param name="UserProfile">The user profile of the newly created admin</param>
/// <param name="CheckoutUrl">Stripe-hosted Checkout URL. Frontend redirects here for payment/trial.</param>
/// <param name="SignupRef">Opaque polling token (base64url signed ref). Frontend stores in sessionStorage and polls GET /signup/status?ref=X.</param>
public sealed record SelfServiceSignupResult(
    string Mode,
    // â”€â”€ active mode fields â”€â”€
    string? AccessToken,
    string? RefreshToken,
    DateTime? ExpiresAt,
    string? TenantId,
    string? TenantCode,
    string? TenantName,
    string? RedirectUrl,
    Identity.Application.DTOs.Admin.AdminResponse? UserProfile,
    // â”€â”€ checkout mode fields â”€â”€
    string? CheckoutUrl,
    string? SignupRef,
    bool RequireMfaEnrollment = false
);
