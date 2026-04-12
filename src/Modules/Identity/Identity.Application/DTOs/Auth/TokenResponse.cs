namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Response DTO for authentication tokens
/// </summary>
public sealed record TokenResponse(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    bool Requires2FA = false,
    /// <summary>Current subscription status (Active, PendingPayment, PastDue, etc.).</summary>
    string? SubscriptionStatus = null,
    /// <summary>Grace period phase when PastDue (Warning, Reduced, Fallback, Expired). Null otherwise.</summary>
    string? GracePhase = null,
    /// <summary>Edition name the tenant is subscribed to.</summary>
    string? EditionName = null
);
