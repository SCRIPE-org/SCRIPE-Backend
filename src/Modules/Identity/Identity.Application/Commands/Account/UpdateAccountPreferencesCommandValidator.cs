using System.Text.RegularExpressions;
using Core.Application.Idempotency;
using FluentValidation;
using Identity.Application.DTOs.Account;
using Identity.Application.Services;
using Identity.Application.Validation;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Strict typed allowlist validator for <see cref="UpdateAccountPreferencesCommand"/>.
/// </summary>
public sealed partial class UpdateAccountPreferencesCommandValidator
    : AbstractValidator<UpdateAccountPreferencesCommand>
{
    private const int MaxCollectionItems = 50;

    private static readonly HashSet<string> AllowedThemeModes = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "light",
        "dark",
        "system",
    };
    private static readonly HashSet<string> AllowedInterfaceDensities = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "compact",
        "default",
        "comfortable",
    };
    private static readonly HashSet<string> AllowedFontSizeScales = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "xs",
        "small",
        "medium",
        "large",
        "xl",
    };
    private static readonly HashSet<string> AllowedAccentHues = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "lime",
        "emerald",
        "cyan",
        "amber",
        "indigo",
        "violet",
        "rose",
        "slate",
        "neutral",
        "default",
    };
    private static readonly HashSet<string> AllowedNumeralSystems = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "latn",
        "arab",
    };
    private static readonly HashSet<string> AllowedCalendarSystems = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "gregory",
        "islamic",
        "dual",
    };
    private static readonly HashSet<string> AllowedFirstDaysOfWeek = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "saturday",
        "sunday",
        "monday",
    };
    private static readonly HashSet<string> AllowedToastPositions = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "top-right",
        "top-left",
        "top-center",
        "bottom-right",
        "bottom-left",
        "bottom-center",
        "top-end",
        "top-start",
        "bottom-end",
        "bottom-start",
    };

    [GeneratedRegex("^[a-z]{2}(?:-[A-Za-z]{2,4})?$", RegexOptions.CultureInvariant)]
    private static partial Regex LanguageCodePattern();

    [GeneratedRegex("^[A-Za-z0-9_+\\-/]{1,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex TimezonePattern();

    /// <summary>Initializes validation rules for <see cref="UpdateAccountPreferencesCommand"/>.</summary>
    public UpdateAccountPreferencesCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
        When(
            v => v.Payload != null,
            () =>
            {
                ConfigureScalarRules();
                ConfigureCollectionAndRecordDisplayRules();
            }
        );
    }

    private void ConfigureScalarRules()
    {
        RuleFor(v => v.Payload!.ThemeMode!)
            .MaximumLength(32)
            .Must(m => AllowedThemeModes.Contains(m.Trim()))
            .WithMessage("Invalid theme mode. Allowed values: light, dark, system.")
            .When(v => !string.IsNullOrWhiteSpace(v.Payload!.ThemeMode));
        RuleFor(v => v.Payload!.InterfaceDensity!)
            .MaximumLength(32)
            .Must(d => AllowedInterfaceDensities.Contains(d.Trim()))
            .WithMessage(
                "Invalid interface density. Allowed values: compact, default, comfortable."
            )
            .When(v => !string.IsNullOrWhiteSpace(v.Payload!.InterfaceDensity));
        RuleFor(v => v.Payload!.FontSizeScale!)
            .MaximumLength(16)
            .Must(f => !string.IsNullOrWhiteSpace(f) && AllowedFontSizeScales.Contains(f.Trim()))
            .WithMessage("Invalid font size scale. Allowed values: xs, small, medium, large, xl.")
            .When(v => v.Payload!.FontSizeScale is not null);
        RuleFor(v => v.Payload!.AccentHue!)
            .MaximumLength(32)
            .Must(a => AllowedAccentHues.Contains(a.Trim()))
            .WithMessage("Invalid accent hue token.")
            .When(v => !string.IsNullOrWhiteSpace(v.Payload!.AccentHue));
        RuleFor(v => v.Payload!.TypographyScale!.Value)
            .InclusiveBetween(85, 150)
            .WithMessage("Typography scale must be between 85 and 150.")
            .When(v => v.Payload!.TypographyScale.HasValue);
        RuleFor(v => v.Payload!.LanguageCode!)
            .MaximumLength(16)
            .Must(l => LanguageCodePattern().IsMatch(l.Trim()))
            .WithMessage("Invalid language code format.")
            .When(v => !string.IsNullOrWhiteSpace(v.Payload!.LanguageCode));
        RuleFor(v => v.Payload!.OperatingTimezone!)
            .MaximumLength(64)
            .Must(IsValidIanaTimezone)
            .WithMessage("Invalid IANA operating timezone identifier.")
            .When(v => !string.IsNullOrWhiteSpace(v.Payload!.OperatingTimezone));
        RuleFor(v => v.Payload!.NumeralSystem!)
            .MaximumLength(32)
            .Must(n => AllowedNumeralSystems.Contains(n.Trim()))
            .WithMessage("Invalid numeral system. Allowed values: latn, arab.")
            .When(v => !string.IsNullOrWhiteSpace(v.Payload!.NumeralSystem));
        RuleFor(v => v.Payload!.CalendarSystem!)
            .MaximumLength(32)
            .Must(c => AllowedCalendarSystems.Contains(c.Trim()))
            .WithMessage("Invalid calendar system. Allowed values: gregory, islamic, dual.")
            .When(v => !string.IsNullOrWhiteSpace(v.Payload!.CalendarSystem));
        RuleFor(v => v.Payload!.FirstDayOfWeek!)
            .MaximumLength(16)
            .Must(d => AllowedFirstDaysOfWeek.Contains(d.Trim()))
            .WithMessage("Invalid first day of week. Allowed values: saturday, sunday, monday.")
            .When(v => !string.IsNullOrWhiteSpace(v.Payload!.FirstDayOfWeek));
        RuleFor(v => v.Payload!.ToastPosition!)
            .MaximumLength(32)
            .Must(p => AllowedToastPositions.Contains(p.Trim()))
            .WithMessage("Invalid toast position option.")
            .When(v => !string.IsNullOrWhiteSpace(v.Payload!.ToastPosition));
        RuleFor(v => v.Payload!.StartupTarget!)
            .MaximumLength(LandingTargetParser.MaxTokenLength)
            .Must(LandingTargetParser.IsSyntaxValid)
            .WithMessage("Invalid startup target format.")
            .When(v => !v.Payload!.ClearStartupTarget && v.Payload!.StartupTarget != null);
    }

    private void ConfigureCollectionAndRecordDisplayRules()
    {
        RuleFor(v => v.Payload!.Hotkeys!)
            .Must(list => list.Count <= MaxCollectionItems && list.All(IsValidHotkey))
            .WithMessage("Invalid or unsafe hotkey entries.")
            .When(v => v.Payload!.Hotkeys != null);

        RuleFor(v => v.Payload!.SavedPresets!)
            .Must(list => list.Count <= MaxCollectionItems && list.All(IsValidPreset))
            .WithMessage("Invalid or unsafe saved preset entries.")
            .When(v => v.Payload!.SavedPresets != null);

        When(
            v => v.Payload!.RecordDisplay != null,
            () =>
            {
                RuleFor(v => v.Payload!.RecordDisplay!.Global).NotNull();
                RuleFor(v => v.Payload!.RecordDisplay!.Global.ViewMode)
                    .Must(RecordDisplayPreferencesHelper.IsValidViewMode)
                    .WithMessage("Invalid global record view mode.")
                    .When(v => v.Payload!.RecordDisplay!.Global is not null);
                RuleFor(v => v.Payload!.RecordDisplay!.Global.EditMode)
                    .Must(RecordDisplayPreferencesHelper.IsValidEditMode)
                    .WithMessage("Invalid global record edit mode.")
                    .When(v => v.Payload!.RecordDisplay!.Global is not null);
                RuleFor(v => v.Payload!.RecordDisplay!.Registries)
                    .Must(AreRegistryOverridesValid)
                    .WithMessage("One or more registry record display overrides are invalid.");
            }
        );
    }

    private static bool IsValidHotkey(AccountHotkeyItemDto? h) =>
        h is not null
        && !string.IsNullOrWhiteSpace(h.ActionId)
        && h.ActionId.Length <= 64
        && !string.IsNullOrWhiteSpace(h.Label)
        && h.Label.Length <= 100
        && (h.KeyCombo is null || h.KeyCombo.Length <= 32)
        && IsSafeText(h.ActionId)
        && IsSafeText(h.Label)
        && IsSafeText(h.KeyCombo);

    private static bool IsValidPreset(AccountSavedPresetDto? s) =>
        s is not null
        && !string.IsNullOrWhiteSpace(s.Id)
        && s.Id.Length <= 64
        && !string.IsNullOrWhiteSpace(s.Name)
        && s.Name.Length <= 100
        && (s.Module is null || s.Module.Length <= 64)
        && IsSafeText(s.Id)
        && IsSafeText(s.Name)
        && IsSafeText(s.Module);

    private static bool AreRegistryOverridesValid(
        IReadOnlyDictionary<string, RecordDisplayRegistryOverrideDto>? registries
    )
    {
        if (registries is null)
            return true;
        if (registries.Count > RecordDisplayPreferencesHelper.MaxRegistryOverridesPerContext)
            return false;
        foreach (var (key, ov) in registries)
        {
            if (!RecordDisplayPreferencesHelper.IsValidRegistryKey(key) || ov is null)
                return false;
            if (
                ov.ViewMode is not null
                && !RecordDisplayPreferencesHelper.IsValidRegistryViewMode(ov.ViewMode)
            )
                return false;
            if (
                ov.EditMode is not null
                && !RecordDisplayPreferencesHelper.IsValidRegistryEditMode(ov.EditMode)
            )
                return false;
        }
        return true;
    }

    private static bool IsValidIanaTimezone(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var trimmed = value.Trim();
        if (!TimezonePattern().IsMatch(trimmed))
            return false;

        return string.Equals(trimmed, "UTC", StringComparison.OrdinalIgnoreCase)
            || TimeZoneInfo.TryConvertIanaIdToWindowsId(trimmed, out _)
            || TimeZoneInfo.TryFindSystemTimeZoneById(trimmed, out _);
    }

    private static bool IsSafeText(string? value) =>
        string.IsNullOrEmpty(value)
        || !BrandingJsonSanitizer.ContainsDangerousCssOrScript(value, out _);
}
