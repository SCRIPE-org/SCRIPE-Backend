using System;
using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// 1:1 Versioned workstation ergonomics, accessibility, regional telemetry, AI copilot, and notification preferences.
/// </summary>
public class AdminPreference : AuditableEntity<Guid>
{
    /// <summary>Owning administrator identifier (1:1).</summary>
    public Guid AdminId { get; set; }

    /// <summary>Navigation property to the owning administrator.</summary>
    public virtual Admin? Admin { get; set; }

    /// <summary>Optional tenant scope for tenant-affiliated administrators.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Schema version for forward-compatible preference migrations.</summary>
    public int SchemaVersion { get; set; } = 1;

    /// <summary>Relay vNext theme mode (dark, light, system).</summary>
    [MaxLength(32)]
    public string ThemeMode { get; set; } = "dark";

    /// <summary>Active club accent hue token (signal-lime, ahly-crimson, mineral-cyan, royal-gold).</summary>
    [MaxLength(32)]
    public string AccentHue { get; set; } = "signal-lime";

    /// <summary>Interface spacing density (comfortable, compact).</summary>
    [MaxLength(32)]
    public string InterfaceDensity { get; set; } = "comfortable";

    /// <summary>Broadcast / Projector Privacy Blur mode (Alt+P) state.</summary>
    public bool PrivacyBlurEnabled { get; set; }

    /// <summary>Pitch-side outdoor sunlight ultra-contrast mode.</summary>
    public bool SunlightModeEnabled { get; set; }

    /// <summary>Color-blind tactical palette mode (none, protanopia, deuteranopia, tritanopia).</summary>
    [MaxLength(32)]
    public string ColorBlindMode { get; set; } = "none";

    /// <summary>Reduced motion accessibility preference.</summary>
    public bool ReducedMotionEnabled { get; set; }

    /// <summary>Screen-reader ARIA verbosity level (standard, verbose, tactical).</summary>
    [MaxLength(32)]
    public string AriaVerbosity { get; set; } = "standard";

    /// <summary>Typography scale percentage (90, 100, 110, 120).</summary>
    public int TypographyScale { get; set; } = 100;

    /// <summary>Preferred UI language code (en, ar).</summary>
    [MaxLength(16)]
    public string LanguageCode { get; set; } = "en";

    /// <summary>IANA operating timezone for local display of UTC timestamps.</summary>
    [MaxLength(64)]
    public string OperatingTimezone { get; set; } = "Africa/Cairo";

    /// <summary>Numeral rendering system (latn: 123, arab: ١٢٣).</summary>
    [MaxLength(32)]
    public string NumeralSystem { get; set; } = "latn";

    /// <summary>Calendar display mode (gregory, hijri-dual).</summary>
    [MaxLength(32)]
    public string CalendarSystem { get; set; } = "gregory";

    /// <summary>First day of the operational week (Saturday, Sunday, Monday).</summary>
    [MaxLength(16)]
    public string FirstDayOfWeek { get; set; } = "Saturday";

    /// <summary>Athletic telemetry measurement unit system (metric: km/h, kg, °C | imperial: mph, lbs, °F).</summary>
    [MaxLength(32)]
    public string TelemetryUnitSystem { get; set; } = "metric";

    /// <summary>JSON configuration for Tactical Identity Canvas (formation, pressing height, build-up style).</summary>
    [MaxLength(4000)]
    public string TacticalIdentityJson { get; set; } = "{}";

    /// <summary>JSON configuration for SCRIPE AI Tactical Copilot persona, metric weights, and UTC briefing schedule.</summary>
    [MaxLength(4000)]
    public string AiCopilotPersonaJson { get; set; } = "{}";

    /// <summary>JSON configuration for multi-channel alert routing and Match-Day Kickoff Focus Mode.</summary>
    [MaxLength(4000)]
    public string NotificationMatrixJson { get; set; } = "{}";

    /// <summary>JSON configuration for custom hotkeys and default landing workspace per branch.</summary>
    [MaxLength(4000)]
    public string LaunchpadHotkeysJson { get; set; } = "{}";

    /// <summary>JSON array of saved filter presets and recent background exports.</summary>
    [MaxLength(4000)]
    public string SavedPresetsJson { get; set; } = "[]";

    /// <summary>JSON ledger of B2B scouting expenses and B2B2C guardian wallet preferences.</summary>
    [MaxLength(4000)]
    public string ExpenseLedgerJson { get; set; } = "{}";
}
