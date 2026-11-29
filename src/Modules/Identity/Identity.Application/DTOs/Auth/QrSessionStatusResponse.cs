using System.Text.Json.Serialization;

namespace Identity.Application.DTOs.Auth;

/// <summary>Response for QR session status polling</summary>
/// <param name="Status">"pending", "scanned", "approved", "expired", "rejected", "consumed"</param>
/// <param name="AccessToken">JWT — only present when status = "approved" (one-time delivery)</param>
/// <param name="ExpiresAt">Token expiry — only present when status = "approved"</param>
/// <param name="ApproverName">Display name of the admin who approved (UX feedback)</param>
/// <param name="UserProfile">Profile of logged-in admin (avoids extra getCurrentPrincipal round-trip)</param>
/// <param name="DefaultRedirectPath">Redirect path after login</param>
/// <param name="RefreshToken">
/// Refresh token for the collecting device. NEVER serialized into the JSON body: the controller moves it into the
/// httpOnly refresh cookie (same contract as every other login endpoint).
/// </param>
/// <param name="StaySignedIn">Whether the refresh cookie is persistent. Never serialized (controller-only).</param>
public sealed record QrSessionStatusResponse(
    string Status,
    string? AccessToken,
    DateTime? ExpiresAt,
    string? ApproverName,
    Identity.Application.DTOs.Admin.AdminResponse? UserProfile,
    string? DefaultRedirectPath,
    [property: JsonIgnore] string? RefreshToken = null,
    [property: JsonIgnore] bool StaySignedIn = false,
    string? SubscriptionStatus = null,
    string? GracePhase = null,
    string? EditionName = null,
    bool MustChangePassword = false,
    bool RequireMfaEnrollment = false
);
