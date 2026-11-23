using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Response DTO for Page 2: /account/security (Password, 2FA, WebAuthn Passkeys, Sudo &amp; Lockdown).
/// </summary>
/// <param name="SecurityScore">Computed security posture score (0–100).</param>
/// <param name="IsTwoFactorEnabled">Whether TOTP two-factor authentication is active.</param>
/// <param name="BackupCodesRemaining">Number of unused MFA recovery backup codes.</param>
/// <param name="PasswordLastChangedUtc">UTC timestamp of the last password change, if recorded.</param>
/// <param name="IsPasswordExpired">Whether the administrator's password has exceeded policy lifetime.</param>
/// <param name="DaysUntilPasswordExpiry">Remaining days before password expiration, if bounded.</param>
/// <param name="Passkeys">Enrolled WebAuthn/FIDO2 passkey credentials.</param>
/// <param name="IsSudoElevated">Whether an elevated Sudo window is currently active.</param>
/// <param name="SudoExpiresAtUtc">UTC expiration timestamp of the active Sudo window.</param>
/// <param name="AllowedCidrs">Configured CIDR IP allowlist entries.</param>
/// <param name="ClientIpAddress">Caller IP address observed on the current request.</param>
/// <param name="IsClientIpAllowed">Whether the caller's IP matches the configured CIDR allowlist.</param>
/// <param name="RowVersion">Optimistic concurrency token for the security profile.</param>
/// <param name="AvailableSsoProviders">Real, active, admin-enabled enterprise SSO providers the caller may link (scope-aware).</param>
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
    bool IsClientIpAllowed,
    byte[]? RowVersion = null,
    string? SudoMethodUsed = null,
    string? MandatoryFactorPolicy = null,
    IReadOnlyList<string>? AvailableSudoMethods = null,
    bool IsTwoFactorFeatureEnabled = true,
    bool IsSsoFeatureEnabled = true,
    bool IsSecurityPageEnabled = true,
    IReadOnlyList<AvailableSsoProviderDto>? AvailableSsoProviders = null,
    PasswordPolicyDto? PasswordPolicy = null
);
