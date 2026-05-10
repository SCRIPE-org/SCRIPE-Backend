using Plugins.Domain.Entities;
using Plugins.Domain.Enums;

namespace Plugins.Domain.Specifications;

public static class PluginSpecifications
{
    public static IQueryable<PluginInstallation> ByTenant(this IQueryable<PluginInstallation> q, Guid tenantId)
        => q.Where(x => x.TenantId == tenantId);

    public static IQueryable<PluginInstallation> Active(this IQueryable<PluginInstallation> q)
        => q.Where(x => x.Status == InstallationStatus.Active);

    public static IQueryable<PluginDefinition> Published(this IQueryable<PluginDefinition> q)
        => q.Where(x => x.Status == PluginStatus.Published);

    public static IQueryable<PluginDefinition> ByTier(this IQueryable<PluginDefinition> q, PluginTier tier)
        => q.Where(x => x.Tier == tier);
}
