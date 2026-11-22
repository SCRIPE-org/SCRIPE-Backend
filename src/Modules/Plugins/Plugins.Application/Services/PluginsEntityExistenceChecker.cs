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
/// PluginDefinition has no TenantId column at all -- it is a platform-level admin registry
/// entity (view/create/update/delete gated purely by the plugins_definition permission, not
/// tenant membership), so there is no ambient tenant filter to rely on and the tenantId
/// parameter is simply unused for that key, same as IntegrationsEntityExistenceChecker's
/// treatment of fully platform-scoped rows.
/// </summary>
public sealed class PluginsEntityExistenceChecker(
    IPluginInstallationRepository installations,
    IPluginDefinitionRepository definitions
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } =
    ["plugins.installation", "plugins.definition"];

    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        return entityTypeKey switch
        {
            "plugins.installation" => await installations.GetByIdAsync(entityId, ct) is not null,
            "plugins.definition" => await definitions.GetByIdAsync(entityId, ct) is not null,
            _ => false,
        };
    }

    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (entityIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        IReadOnlyList<Guid> found = entityTypeKey switch
        {
            "plugins.installation" => (
                await installations.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "plugins.definition" => (await definitions.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            _ => [],
        };

        return found.ToHashSet();
    }
}
