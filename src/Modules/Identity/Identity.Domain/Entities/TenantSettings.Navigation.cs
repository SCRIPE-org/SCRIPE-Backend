namespace Identity.Domain.Entities;

/// <summary>
/// Navigation, legal link, concurrency version, and governed overview layout fields on <see cref="TenantSettings"/>.
/// </summary>
public partial class TenantSettings
{
    /// <summary>
    /// Link to Terms of Service page, shown on login footer.
    /// </summary>
    [System.ComponentModel.DataAnnotations.MaxLength(500)]
    public string? TermsOfServiceUrl { get; set; }

    /// <summary>
    /// Link to Privacy Policy page, shown on login footer.
    /// </summary>
    [System.ComponentModel.DataAnnotations.MaxLength(500)]
    public string? PrivacyPolicyUrl { get; set; }

    /// <summary>
    /// Optimistic concurrency version. Incremented on every publish.
    /// Clients must send expectedVersion on publish — server returns 409 if stale.
    /// </summary>
    public int SettingsVersion { get; set; }

    /// <summary>
    /// Emergency safe mode. When true, all tenant branding is bypassed and platform defaults are used.
    /// Only system admins can toggle this.
    /// </summary>
    public bool IsSafeMode { get; set; }

    /// <summary>
    /// Governed Tenant Command Center (/overview) widget grid layout JSON.
    /// Decoupled from legacy DashboardThemeJson (CUST-063 / WGT-DEC-02).
    /// </summary>
    [System.ComponentModel.DataAnnotations.MaxLength(10000)]
    public string? OverviewLayoutJson { get; set; }

    /// <summary>
    /// Typed tenant default UI theme mode ("light", "dark", or "system").
    /// When null, reads fall back to legacy <see cref="TenantSettings.DashboardThemeJson"/>.
    /// </summary>
    [System.ComponentModel.DataAnnotations.MaxLength(16)]
    public string? DefaultThemeMode { get; set; }

    /// <summary>
    /// Typed tenant default interface language code ("en" or "ar").
    /// When null, reads fall back to legacy <see cref="TenantSettings.DashboardThemeJson"/>.
    /// </summary>
    [System.ComponentModel.DataAnnotations.MaxLength(16)]
    public string? DefaultLanguage { get; set; }

    /// <summary>
    /// Typed tenant default sidebar collapsed state.
    /// When null, reads fall back to legacy <see cref="TenantSettings.DashboardThemeJson"/>.
    /// </summary>
    public bool? DefaultSidebarCollapsed { get; set; }

    /// <summary>
    /// Typed policy controlling whether individual users may override tenant display defaults.
    /// When null, reads fall back to legacy <see cref="TenantSettings.AllowAdminThemeOverride"/>.
    /// </summary>
    public bool? AllowUserPreferenceOverride { get; set; }

    /// <summary>
    /// Typed JSON path allowlist controlling which personal preference paths users may override.
    /// When null or empty, reads fall back to legacy <see cref="TenantSettings.AllowedAdminSettingsJson"/>.
    /// </summary>
    [System.ComponentModel.DataAnnotations.MaxLength(5000)]
    public string? AllowedUserPreferencePathsJson { get; set; }

    // ===== NAVIGATION =====
    /// <summary>Navigation property to the owning tenant.</summary>
    public virtual Tenant Tenant { get; set; } = null!;

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
