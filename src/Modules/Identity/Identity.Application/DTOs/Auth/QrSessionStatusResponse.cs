namespace Identity.Application.DTOs.Auth;

/// <summary>Response for QR session status polling</summary>
/// <param name="Status">"pending", "scanned", "approved", "expired", "rejected", "consumed"</param>
/// <param name="AccessToken">JWT — only present when status = "approved" (one-time delivery)</param>
/// <param name="ExpiresAt">Token expiry — only present when status = "approved"</param>
/// <param name="ApproverName">Display name of the admin who approved (UX feedback)</param>
/// <param name="UserProfile">Profile of logged-in admin (avoids extra getCurrentPrincipal round-trip)</param>
/// <param name="DefaultRedirectPath">Redirect path after login</param>
public sealed record QrSessionStatusResponse(
    string Status,
    string? AccessToken,
    DateTime? ExpiresAt,
    string? ApproverName,
    Identity.Application.DTOs.Admin.AdminResponse? UserProfile,
    string? DefaultRedirectPath
);
