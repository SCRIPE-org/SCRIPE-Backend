using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Update system-level customization defaults (system admin only).
/// </summary>
public sealed record UpdateSystemSettingsCommand(
    string? DefaultThemeJson = null,
    string? LayoutCatalogJson = null,
    string? SlotRegistryJson = null,
    string? LoginBrandingJson = null,
    string? SlotConfigJson = null,
    string? DraftBrandingJson = null,
    string? DefaultCompanyName = null,
    string? DefaultLogoUrl = null,
    string? DefaultFaviconUrl = null,
    string? DefaultLoginHeadline = null,
    string? DefaultLoginSubtitle = null,
    string? DefaultPrimaryColor = null,
    string? DefaultSecondaryColor = null,
    string? DefaultTermsOfServiceUrl = null,
    string? DefaultPrivacyPolicyUrl = null,
    string? DashboardThemeJson = null,
    string? DraftDashboardThemeJson = null
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when system defaults are updated.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["SystemSettings:", "TenantBranding:", "TenantSettings:"];

    /// <summary>Gets or sets the optimistic concurrency token for system settings updates.</summary>
    public byte[]? RowVersion { get; set; }
}
