namespace Identity.Application.DTOs.Account;

/// <summary>
/// Telemetry HUD summary displayed in the B2B Enterprise Account Console header.
/// </summary>
/// <param name="SecurityScore">Computed account security posture score (0–100).</param>
/// <param name="SecurityTierLabel">Human-readable security tier label (e.g., Sovereign, Strong, Standard).</param>
/// <param name="IsSudoElevated">Whether the administrator currently holds an active Sudo elevation window.</param>
/// <param name="SudoExpiresAtUtc">UTC expiration timestamp of the active Sudo window, if elevated.</param>
/// <param name="ActiveSessionsCount">Number of active login sessions for the administrator.</param>
/// <param name="RegisteredPasskeysCount">Number of active WebAuthn/FIDO2 passkeys enrolled.</param>
/// <param name="IsTwoFactorEnabled">Whether TOTP two-factor authentication is enabled.</param>
/// <param name="ActiveEditionName">Active subscription edition display name.</param>
/// <param name="ActiveBranchName">Active operational branch name.</param>
/// <param name="IsAvailableForOperations">Whether the administrator is marked available for operations.</param>
/// <param name="SupportVerificationPin">Rotating support verification PIN assigned to the account.</param>
public sealed record AccountTelemetryHudDto(
    int SecurityScore,
    string SecurityTierLabel,
    bool IsSudoElevated,
    DateTime? SudoExpiresAtUtc,
    int ActiveSessionsCount,
    int RegisteredPasskeysCount,
    bool IsTwoFactorEnabled,
    string? ActiveEditionName,
    string? ActiveBranchName,
    bool IsAvailableForOperations,
    string? SupportVerificationPin
);
