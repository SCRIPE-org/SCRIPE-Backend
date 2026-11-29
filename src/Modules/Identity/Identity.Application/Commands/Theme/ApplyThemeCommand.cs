using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Apply a theme to the current tenant's draft branding.
/// Core flow: Copy ThemeDataJson to DraftBrandingJson with optional merge mode.
/// All merge logic, edition validation, and usage tracking done server-side.
/// Does NOT auto-publish — tenant must still publish via PublishTenantBrandingCommand.
/// Requires: branding.manage permission (or tenant_settings.update).
/// </summary>
public sealed record ApplyThemeCommand(
    string Slug,
    bool MergeWithCurrent = false,
    Guid? TargetTenantId = null
) : ICommand, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a theme is applied.</summary>
    public string[] CachePrefixesToInvalidate => ["Themes:", "TenantBranding:", "TenantSettings:"];
}
