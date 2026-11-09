using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Keyboard shortcut mapping item in /account/preferences.
/// </summary>
public sealed record AccountHotkeyItemDto(string ActionId, string Label, string KeyCombo);

/// <summary>
/// Saved workstation layout preset item in /account/preferences.
/// </summary>
public sealed record AccountSavedPresetDto(string Id, string Name, string Module, bool IsDefault);

/// <summary>
/// Response DTO for Page 7: /account/preferences (Workstation, Theme, Density & Regional Formatting).
/// </summary>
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
    IReadOnlyList<AccountSavedPresetDto> SavedPresets
);

/// <summary>
/// Request payload for PUT /api/v1/account/preferences.
/// </summary>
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
    IReadOnlyList<AccountSavedPresetDto>? SavedPresets = null
);
