using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Permission Repository component within the identity, billing, or system layers.
/// </summary>
public class PermissionRepository : Repository<Permission, Guid>, IPermissionRepository
{
    /// <summary>
    /// Initializes a new instance of <see cref="PermissionRepository"/>.
    /// </summary>
    public PermissionRepository(IdentityDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<Permission?> GetByCodeAsync(
        string resource,
        string action,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new PermissionByCodeSpec(resource, action))
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Permission>> GetByCategoryAsync(
        string category,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new PermissionByCategorySpec(category))
            .OrderBy(p => p.DisplayOrder)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Permission>> GetByRoleIdAsync(
        Guid roleId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(p => p.RolePermissions.Any(rp => rp.RoleId == roleId))
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Permission>> GetFilteredAsync(
        string? category,
        string? search,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().Where(p => !p.IsDeleted);

        if (!string.IsNullOrEmpty(category))
        {
            var normalizedCategory = category.ToLowerInvariant();
            query = query.Where(p =>
                p.Category != null && p.Category.ToLower() == normalizedCategory
            );
        }

        if (!string.IsNullOrEmpty(search))
        {
            var s = search.ToLowerInvariant();
            query = query.Where(p =>
                p.Resource.ToLower().Contains(s)
                || p.Action.ToLower().Contains(s)
                || (p.DescriptionEn != null && p.DescriptionEn.ToLower().Contains(s))
                || (p.DescriptionAr != null && p.DescriptionAr.ToLower().Contains(s))
            );
        }

        return await query
            .OrderBy(p => p.Category)
            .ThenBy(p => p.DisplayOrder)
            .ThenBy(p => p.Resource)
            .ThenBy(p => p.Action)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Permission>> GetByIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken ct = default
    )
    {
        var distinctIds = ids.Distinct().ToArray();
        if (distinctIds.Length == 0)
            return Array.Empty<Permission>();

        return await AsNoTracking().Where(p => distinctIds.Contains(p.Id)).ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetIdsByRequiredModuleAsync(
        string requiredModule,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new PermissionByModuleSpec(requiredModule))
            .Select(p => p.Id)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetAllModuleTaggedIdsAsync(
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new PermissionModuleTaggedSpec())
            .Select(p => p.Id)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<
        IReadOnlyList<(Guid Id, string? RequiredFeature, bool PlatformOnly)>
    > GetByModulesWithFeaturesAsync(IEnumerable<string> modules, CancellationToken ct = default)
    {
        var moduleList = modules.ToList();
        if (moduleList.Count == 0)
            return Array.Empty<(Guid Id, string? RequiredFeature, bool PlatformOnly)>();

        var results = await AsNoTracking()
            .Where(p =>
                p.RequiredModule != null && moduleList.Contains(p.RequiredModule) && !p.IsDeleted
            )
            .Select(p => new
            {
                p.Id,
                p.RequiredFeature,
                p.PlatformOnly,
            })
            .ToListAsync(ct);

        return results.Select(r => (r.Id, r.RequiredFeature, r.PlatformOnly)).ToList();
    }

    /// <inheritdoc />
    public async Task<
        IReadOnlyList<(Guid Id, string Code, string? RequiredFeature, bool PlatformOnly)>
    > GetByModulesWithCodesAndFeaturesAsync(
        IEnumerable<string> modules,
        CancellationToken ct = default
    )
    {
        var moduleList = modules.ToList();
        if (moduleList.Count == 0)
            return Array.Empty<(
                Guid Id,
                string Code,
                string? RequiredFeature,
                bool PlatformOnly
            )>();

        var results = await AsNoTracking()
            .Where(p =>
                p.RequiredModule != null && moduleList.Contains(p.RequiredModule) && !p.IsDeleted
            )
            .Select(p => new
            {
                p.Id,
                Code = p.Resource + "." + p.Action,
                p.RequiredFeature,
                p.PlatformOnly,
            })
            .ToListAsync(ct);

        return results.Select(r => (r.Id, r.Code, r.RequiredFeature, r.PlatformOnly)).ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetIdsByCodesAsync(
        IEnumerable<string> codes,
        CancellationToken ct = default
    )
    {
        var codeList = codes.ToList();
        if (codeList.Count == 0)
            return Array.Empty<Guid>();

        // Separate wildcards ("admins.*") from exact codes ("admins.view")
        var wildcardResources = codeList
            .Where(c => c.EndsWith(".*"))
            .Select(c => c[..^2]) // "admins.*" → "admins"
            .ToHashSet();

        var exactCodes = codeList.Where(c => !c.EndsWith(".*")).ToList();

        // Parse exact codes into (resource, action) pairs
        var exactPairs = exactCodes
            .Select(c => c.Split('.', 2))
            .Where(parts => parts.Length == 2)
            .Select(parts => new { Resource = parts[0], Action = parts[1] })
            .ToList();

        var query = AsNoTracking().Where(p => !p.IsDeleted);

        // Build predicate: wildcard matches OR exact matches
        var ids = await query
            .Where(p =>
                wildcardResources.Contains(p.Resource)
                || exactPairs.Any(ep => ep.Resource == p.Resource && ep.Action == p.Action)
            )
            .Select(p => p.Id)
            .ToListAsync(ct);

        return ids;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetPlatformOnlyCodesAsync(
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(p => p.PlatformOnly && !p.IsDeleted)
            .Select(p => p.Resource + "." + p.Action)
            .ToListAsync(ct);
    }
}
