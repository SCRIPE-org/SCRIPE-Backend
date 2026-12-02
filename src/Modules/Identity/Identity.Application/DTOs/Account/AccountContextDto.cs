using Identity.Application.DTOs.Admin;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Aggregate context response for GET /api/v1/account/context.
/// </summary>
/// <param name="Admin">Core administrator profile details.</param>
/// <param name="TelemetryHud">Header telemetry summary for the Account Console.</param>
/// <param name="ThemeMode">Preferred UI theme mode.</param>
/// <param name="AccentHue">Preferred UI accent hue token.</param>
/// <param name="InterfaceDensity">Preferred UI layout density.</param>
/// <param name="PrivacyBlurEnabled">Whether privacy blur mode is enabled.</param>
/// <param name="LanguageCode">Preferred ISO language code.</param>
/// <param name="OperatingTimezone">Preferred IANA operating timezone identifier.</param>
/// <param name="NumeralSystem">Preferred numeral rendering system.</param>
public sealed record AccountContextDto(
    AdminResponse Admin,
    AccountTelemetryHudDto TelemetryHud,
    string ThemeMode,
    string AccentHue,
    string InterfaceDensity,
    bool PrivacyBlurEnabled,
    string LanguageCode,
    string OperatingTimezone,
    string NumeralSystem,
    AccountPrincipalContextDto? PrincipalContext = null,
    AccountFeatureFlagsDto? FeatureFlags = null
);
