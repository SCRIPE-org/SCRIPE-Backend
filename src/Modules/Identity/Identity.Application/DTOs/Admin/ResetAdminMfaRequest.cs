namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request payload for an administrator-initiated MFA recovery reset for another administrator.
/// </summary>
/// <param name="Reason">Optional administrative audit reason for resetting MFA.</param>
/// <param name="RevokePasskeys">When true, also soft-deletes registered WebAuthn passkeys for the target administrator.</param>
public sealed record ResetAdminMfaRequest(string? Reason = null, bool RevokePasskeys = false);
