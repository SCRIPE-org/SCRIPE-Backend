using System.ComponentModel.DataAnnotations;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Response DTO for Page 2: /account/security (Password, 2FA, WebAuthn Passkeys, Sudo & Lockdown).
/// </summary>
public sealed record AccountSecurityDto(
    int SecurityScore,
    bool IsTwoFactorEnabled,
    int BackupCodesRemaining,
    DateTime? PasswordLastChangedUtc,
    bool IsPasswordExpired,
    int? DaysUntilPasswordExpiry,
    IReadOnlyList<PasskeyListResponse> Passkeys,
    bool IsSudoElevated,
    DateTime? SudoExpiresAtUtc,
    IReadOnlyList<string> AllowedCidrs,
    string? ClientIpAddress,
    bool IsClientIpAllowed
);

/// <summary>
/// Request payload for PUT /api/v1/account/security.
/// Supports Sudo elevation, CIDR allowlist updates, and Emergency Account Lockdown.
/// </summary>
public sealed record UpdateAccountSecurityRequest(
    IReadOnlyList<string>? AllowedCidrs = null,
    bool ElevateSudo = false,
    [MaxLength(128)] string? StepUpVerificationCode = null,
    bool TriggerEmergencyLockdown = false,
    [MaxLength(100)] string? LockdownConfirmationPhrase = null
);
