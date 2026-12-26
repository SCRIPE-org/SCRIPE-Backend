using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// Persisted workstation and regional formatting preferences per Administrator.
/// Synced between client local state and server database across devices.
/// </summary>
public class UserPreference : AuditableEntity<Guid>, IConcurrencyAwareEntity
{
    /// <summary>The administrator who owns these workstation preferences.</summary>
    public Guid UserId { get; set; }

    /// <summary>Navigation property to the owning administrator.</summary>
    public virtual global::Identity.Domain.Entities.User User { get; set; } = null!;

    /// <summary>Optional tenant scope for tenant-specific preference overrides.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Version number of the client preference schema.</summary>
    public int SchemaVersion { get; set; } = 5;

    /// <summary>Theme mode: "dark", "light", or "system".</summary>
    [MaxLength(32)]
    public string ThemeMode { get; set; } = "dark";

    /// <summary>Relay vNext accent hue token (e.g. "lime", "emerald", "cyan", "amber").</summary>
    [MaxLength(32)]
    public string AccentHue { get; set; } = "lime";

    /// <summary>UI density mode: "compact", "default", or "comfortable".</summary>
    [MaxLength(32)]
    public string InterfaceDensity { get; set; } = "comfortable";

    /// <summary>Whether Broadcast / Screen-Share Privacy Blur (Alt+P) is active by default.</summary>
    public bool PrivacyBlurEnabled { get; set; }

    /// <summary>Whether reduced motion / zero spring physics is enforced.</summary>
    public bool ReducedMotionEnabled { get; set; }

    /// <summary>Whether WCAG high-contrast mode is enabled for this administrator.</summary>
    public bool HighContrastEnabled { get; set; }

    /// <summary>Governed root font-size scale: "xs", "small", "medium", "large", or "xl".</summary>
    [MaxLength(16)]
    public string FontSizeScale { get; set; } = "medium";

    /// <summary>Whether the navigation sidebar starts collapsed by default for this user.</summary>
    public bool SidebarCollapsedByDefault { get; set; }

    /// <summary>ARIA live region verbosity: "minimal", "standard", or "verbose".</summary>
    [MaxLength(32)]
    public string AriaVerbosity { get; set; } = "standard";

    /// <summary>Typography scale percentage (100, 110, 125).</summary>
    public int TypographyScale { get; set; } = 100;

    /// <summary>Preferred interface language ("en" or "ar").</summary>
    [MaxLength(16)]
    public string LanguageCode { get; set; } = "en";

    /// <summary>IANA operating timezone identifier (e.g. "Africa/Cairo", "UTC").</summary>
    [MaxLength(64)]
    public string OperatingTimezone { get; set; } = "Africa/Cairo";

    /// <summary>Numeral system: "latn" (123) or "arab" (١٢٣).</summary>
    [MaxLength(32)]
    public string NumeralSystem { get; set; } = "latn";

    /// <summary>Calendar display mode: "gregory", "islamic", or "dual".</summary>
    [MaxLength(32)]
    public string CalendarSystem { get; set; } = "gregory";

    /// <summary>First day of week: "saturday", "sunday", or "monday".</summary>
    [MaxLength(16)]
    public string FirstDayOfWeek { get; set; } = "saturday";

    /// <summary>
    /// Viewport position for Sileo toasts:
    /// "top-right", "top-left", "top-center", "bottom-right", "bottom-left", "bottom-center".
    /// Supports logical auto-mirroring in RTL layout.
    /// </summary>
    [MaxLength(32)]
    public string ToastPosition { get; set; } = "top-right";

    /// <summary>JSON-serialized notification channel matrix and quiet hours mirror.</summary>
    [MaxLength(4000)]
    public string? NotificationMatrixJson { get; set; }

    /// <summary>JSON-serialized custom keyboard shortcut overrides.</summary>
    [MaxLength(4000)]
    public string? LaunchpadHotkeysJson { get; set; }

    /// <summary>JSON-serialized saved workstation view presets.</summary>
    [MaxLength(4000)]
    public string? SavedPresetsJson { get; set; }

    /// <summary>JSON dictionary mapping tenant context key (TenantId GUID "D" or "platform") to StartupPreferenceEntryDto.</summary>
    [MaxLength(4000)]
    public string? StartupPreferencesJson { get; set; }

    /// <summary>
    /// JSON dictionary mapping tenant context key (TenantId GUID "D" or "platform")
    /// to S05 record presentation preferences (global defaults and per-registry overrides).
    /// </summary>
    [MaxLength(4000)]
    public string? RecordDisplayPreferencesJson { get; set; }

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
