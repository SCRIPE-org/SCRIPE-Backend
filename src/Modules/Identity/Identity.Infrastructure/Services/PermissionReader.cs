using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Identity-side implementation of the cross-module IPermissionReader interface.
/// Allows Entitlements module to query permissions by module name without
/// depending on Identity domain entities.
/// </summary>
public sealed class PermissionReader : IPermissionReader
{
    private readonly IPermissionRepository _permissionRepo;

    /// <summary>
    /// Initializes a new instance of <see cref="PermissionReader"/>.
    /// </summary>
    public PermissionReader(IPermissionRepository permissionRepo)
    {
        _permissionRepo = permissionRepo;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetPermissionIdsByModuleAsync(
        string requiredModule,
        CancellationToken ct = default
    )
    {
        return await _permissionRepo.GetIdsByRequiredModuleAsync(requiredModule, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetPermissionIdsByModulesAsync(
        IEnumerable<string> requiredModules,
        CancellationToken ct = default
    )
    {
        var result = new List<Guid>();
        foreach (var module in requiredModules)
        {
            var ids = await _permissionRepo.GetIdsByRequiredModuleAsync(module, ct);
            result.AddRange(ids);
        }

        return result.Distinct().ToList();
    }
}
