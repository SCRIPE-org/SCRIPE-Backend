using Identity.Application.DTOs.Admin;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Telemetry HUD summary displayed in the B2B Enterprise Account Console header.
/// </summary>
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
    string SupportVerificationPin
);

/// <summary>
/// Aggregate context response for GET /api/v1/account/context.
/// </summary>
public sealed record AccountContextDto(
    AdminResponse Admin,
    AccountTelemetryHudDto TelemetryHud,
    string ThemeMode,
    string AccentHue,
    string InterfaceDensity,
    bool PrivacyBlurEnabled,
    string LanguageCode,
    string OperatingTimezone,
    string NumeralSystem
);
