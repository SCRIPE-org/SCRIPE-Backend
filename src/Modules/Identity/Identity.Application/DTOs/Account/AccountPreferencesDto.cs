namespace Identity.Application.DTOs.Account;

/// <summary>
/// Response DTO for Page 7: /account/preferences (Workstation, Theme, Density &amp; Regional Formatting).
/// </summary>
/// <param name="SchemaVersion">Preferences schema version integer.</param>
/// <param name="ThemeMode">Active theme mode.</param>
/// <param name="AccentHue">Active accent hue token.</param>
/// <param name="InterfaceDensity">Active interface density.</param>
/// <param name="PrivacyBlurEnabled">Whether privacy blur mode is active.</param>
/// <param name="ReducedMotionEnabled">Whether reduced motion mode is active.</param>
/// <param name="TypographyScale">Typography scale percentage.</param>
/// <param name="LanguageCode">Preferred ISO language code.</param>
/// <param name="OperatingTimezone">Preferred IANA operating timezone identifier.</param>
/// <param name="NumeralSystem">Preferred numeral rendering system.</param>
/// <param name="CalendarSystem">Preferred calendar system identifier.</param>
/// <param name="FirstDayOfWeek">Preferred first day of the week.</param>
/// <param name="ToastPosition">Preferred notification toast position.</param>
/// <param name="Hotkeys">Configured keyboard shortcuts.</param>
/// <param name="SavedPresets">Configured workstation layout presets.</param>
/// <param name="RowVersion">Optimistic concurrency token for the administrator preference record.</param>
public sealed record AccountPreferencesDto(
    int SchemaVersion,
    string ThemeMode,
    string AccentHue,
    string InterfaceDensity,
    bool PrivacyBlurEnabled,
    bool ReducedMotionEnabled,
    int TypographyScale,
    string LanguageCode,
    string OperatingTimezone,
    string NumeralSystem,
    string CalendarSystem,
    string FirstDayOfWeek,
    string ToastPosition,
    IReadOnlyList<AccountHotkeyItemDto> Hotkeys,
    IReadOnlyList<AccountSavedPresetDto> SavedPresets,
    byte[]? RowVersion = null,
    string? ActiveStartupTarget = null,
    string? ActiveContextKey = null,
    bool IsStartupTargetEnforcedByRole = false,
    string? EnforcingRoleName = null,
    bool StartupTargetFallbackActive = false,
    string? StartupTargetFallbackReason = null,
    AccountRecordDisplayPreferencesDto? RecordDisplay = null,
    bool HighContrastEnabled = false,
    string FontSizeScale = "medium",
    bool SidebarCollapsedByDefault = false
);
