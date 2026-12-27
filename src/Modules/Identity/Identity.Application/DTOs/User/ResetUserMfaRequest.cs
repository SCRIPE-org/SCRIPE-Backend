namespace Identity.Application.DTOs.User;

/// <summary>
/// Request payload for an operator-initiated MFA recovery reset for another operator.
/// </summary>
/// <param name="Reason">Optional operational audit reason for resetting MFA.</param>
/// <param name="RevokePasskeys">When true, also soft-deletes registered WebAuthn passkeys for the target operator.</param>
public sealed record ResetUserMfaRequest(string? Reason = null, bool RevokePasskeys = false);
