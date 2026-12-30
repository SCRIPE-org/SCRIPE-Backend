using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Request payload for PUT /api/v1/account/preferences.
/// </summary>
/// <param name="ThemeMode">Optional UI theme mode.</param>
/// <param name="AccentHue">Optional UI accent hue token.</param>
/// <param name="InterfaceDensity">Optional layout density setting.</param>
/// <param name="PrivacyBlurEnabled">Optional privacy blur preference.</param>
/// <param name="ReducedMotionEnabled">Optional reduced motion preference.</param>
/// <param name="TypographyScale">Optional typography scale percentage.</param>
/// <param name="LanguageCode">Optional preferred ISO language code.</param>
/// <param name="OperatingTimezone">Optional IANA operating timezone identifier.</param>
/// <param name="NumeralSystem">Optional numeral rendering system.</param>
/// <param name="CalendarSystem">Optional calendar system identifier.</param>
/// <param name="FirstDayOfWeek">Optional first day of week preference.</param>
/// <param name="ToastPosition">Optional notification toast anchor position.</param>
/// <param name="Hotkeys">Optional updated keyboard shortcut mappings.</param>
/// <param name="SavedPresets">Optional updated workstation layout presets.</param>
public sealed record UpdateAccountPreferencesRequest(
    [MaxLength(32)] string? ThemeMode = null,
    [MaxLength(32)] string? AccentHue = null,
    [MaxLength(32)] string? InterfaceDensity = null,
    bool? PrivacyBlurEnabled = null,
    bool? ReducedMotionEnabled = null,
    int? TypographyScale = null,
    [MaxLength(16)] string? LanguageCode = null,
    [MaxLength(64)] string? OperatingTimezone = null,
    [MaxLength(32)] string? NumeralSystem = null,
    [MaxLength(32)] string? CalendarSystem = null,
    [MaxLength(16)] string? FirstDayOfWeek = null,
    [MaxLength(32)] string? ToastPosition = null,
    IReadOnlyList<AccountHotkeyItemDto>? Hotkeys = null,
    IReadOnlyList<AccountSavedPresetDto>? SavedPresets = null,
    [System.ComponentModel.DataAnnotations.MaxLength(128)] string? StartupTarget = null,
    bool ClearStartupTarget = false,
    AccountRecordDisplayPreferencesDto? RecordDisplay = null,
    bool? HighContrastEnabled = null,
    [MaxLength(16)] string? FontSizeScale = null,
    bool? SidebarCollapsedByDefault = null
)
{
    /// <summary>Gets or sets the optimistic concurrency token for the preference record.</summary>
    public byte[]? RowVersion { get; set; }
}
