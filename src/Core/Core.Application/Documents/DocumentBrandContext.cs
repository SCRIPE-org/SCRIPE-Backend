namespace Core.Application.Documents;

/// <summary>
/// Resolved branding, localization, and color context passed to stateless document renderers.
/// When <see cref="Mode"/> is <see cref="DocumentBrandingMode.TenantWhiteLabel"/> and <see cref="LogoBytes"/>
/// is null, renderers must emit a tenant monogram fallback with zero SCRIPE marks or footers.
/// </summary>
public sealed record DocumentBrandContext(
    DocumentBrandingMode Mode,
    string TenantName,
    string CompanyDisplayName,
    byte[]? LogoBytes,
    string? LogoMimeType,
    string PrimaryHex,
    string AccentHex,
    string LightAccentTextHex,
    string Locale,
    bool IsRtl,
    string? FooterText,
    bool ShowScripeFooterMark
)
{
    /// <summary>
    /// Creates a default SCRIPE Relay / Nexus branded context for the supplied locale and tenant display name.
    /// </summary>
    public static DocumentBrandContext CreateScripeDefault(
        string locale = "en",
        string? tenantName = null,
        string? footerText = null
    )
    {
        var normalizedLocale = string.IsNullOrWhiteSpace(locale)
            ? "en"
            : locale.Trim().ToLowerInvariant();
        var isRtl = normalizedLocale.StartsWith("ar", StringComparison.OrdinalIgnoreCase);
        var displayName = string.IsNullOrWhiteSpace(tenantName) ? "SCRIPE" : tenantName.Trim();

        return new DocumentBrandContext(
            Mode: DocumentBrandingMode.ScripeDefault,
            TenantName: displayName,
            CompanyDisplayName: displayName,
            LogoBytes: null,
            LogoMimeType: null,
            PrimaryHex: NexusDocumentPalette.VoidHex,
            AccentHex: NexusDocumentPalette.SignalLimeHex,
            LightAccentTextHex: NexusDocumentPalette.LightAccentTextHex,
            Locale: normalizedLocale,
            IsRtl: isRtl,
            FooterText: footerText,
            ShowScripeFooterMark: true
        );
    }
}
