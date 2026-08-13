using Core.Application.Abstractions;
using Plugins.Domain.Interfaces;

namespace Plugins.Application.Services;

/// <summary>
/// Tenant scoping is handled by the repository's underlying DbContext (automatic EF query
/// filter on PluginInstallation.TenantId, same as every other read in this module) -- the
/// explicit tenantId parameter is accepted for interface consistency but the ambient filter
/// already does the real enforcement. PluginInstallation.TenantId is non-nullable (simple
/// case, no system-level/tenant-global rows to reason about). Same pattern as
/// PartyKernelEntityExistenceChecker.
/// </summary>
public sealed class PluginsEntityExistenceChecker(
    IPluginInstallationRepository installations
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } = ["plugins.installation"];

    public async Task<bool> ExistsAsync(string entityTypeKey, Guid entityId, Guid? tenantId, CancellationToken ct)
    {
        return entityTypeKey switch
        {
            "plugins.installation" => await installations.GetByIdAsync(entityId, ct) is not null,
            _ => false,
        };
    }
}
