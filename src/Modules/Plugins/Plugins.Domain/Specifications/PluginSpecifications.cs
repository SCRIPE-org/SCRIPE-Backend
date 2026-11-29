using Plugins.Domain.Entities;
using Plugins.Domain.Enums;

namespace Plugins.Domain.Specifications;

/// <summary>
/// IQueryable extension methods for common plugin query filters.
/// Provides reusable predicates for tenant scoping, status filtering, and tier selection.
/// </summary>
public static class PluginSpecifications
{
    /// <summary>Filters installations to those belonging to a specific tenant.</summary>
    public static IQueryable<PluginInstallation> ByTenant(
        this IQueryable<PluginInstallation> q,
        Guid tenantId
    ) => q.Where(x => x.TenantId == tenantId);

    /// <summary>Filters installations to only those with Active status.</summary>
    public static IQueryable<PluginInstallation> Active(this IQueryable<PluginInstallation> q) =>
        q.Where(x => x.Status == InstallationStatus.Active);

    /// <summary>Filters plugin definitions to only those with Published status.</summary>
    public static IQueryable<PluginDefinition> Published(this IQueryable<PluginDefinition> q) =>
        q.Where(x => x.Status == PluginStatus.Published);

    /// <summary>Filters plugin definitions by their execution tier.</summary>
    public static IQueryable<PluginDefinition> ByTier(
        this IQueryable<PluginDefinition> q,
        PluginTier tier
    ) => q.Where(x => x.Tier == tier);
}
