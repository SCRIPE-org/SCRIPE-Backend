using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Handler for GetGroupedPermissionsQuery.
/// Returns ALL permissions from the catalog grouped by Module → Category (backend side).
/// Used by the Permissions page (system admin: full catalog).
/// </summary>
public sealed class GetGroupedPermissionsQueryHandler
    : IRequestHandler<GetGroupedPermissionsQuery, Result<List<PermissionModuleGroup>>>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly IMapper _mapper;

    /// <summary>
    /// Initializes a new instance of <see cref="GetGroupedPermissionsQueryHandler"/>.
    /// </summary>
    /// <param name="permissionRepository">Repository for querying permission definitions.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    public GetGroupedPermissionsQueryHandler(
        IPermissionRepository permissionRepository,
        IMapper mapper
    )
    {
        _permissionRepository = permissionRepository;
        _mapper = mapper;
    }

    /// <summary>
    /// Handles <see cref="GetGroupedPermissionsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<List<PermissionModuleGroup>>> Handle(
        GetGroupedPermissionsQuery request,
        CancellationToken ct
    )
    {
        var allPermissions = await _permissionRepository.GetAllAsync(ct);

        IEnumerable<Identity.Domain.Entities.Permission> filtered = allPermissions;

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var q = request.Search.Trim();
            filtered = filtered.Where(p =>
                (p.Resource?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
                || (p.Action?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
                || (p.NameEn?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
                || (p.DescriptionEn?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
            );
        }

        return BuildModuleGroups(filtered, _mapper);
    }

    // ── Shared grouping logic (used by other handlers too) ─────────────────────
    internal static List<PermissionModuleGroup> BuildModuleGroups(
        IEnumerable<Identity.Domain.Entities.Permission> permissions,
        IMapper mapper
    )
    {
        // Group by module (RequiredModule), then by category
        var byModule = permissions
            .GroupBy(p =>
                string.IsNullOrWhiteSpace(p.RequiredModule) ? "General" : p.RequiredModule
            )
            .OrderBy(g => g.Key);

        var result = new List<PermissionModuleGroup>();

        foreach (var moduleGroup in byModule)
        {
            var byCategory = moduleGroup
                .GroupBy(p => string.IsNullOrWhiteSpace(p.Category) ? "General" : p.Category)
                .OrderBy(g => g.Key);

            var categories = byCategory
                .Select(catGroup =>
                {
                    var perms = catGroup
                        .OrderBy(p => p.DisplayOrder)
                        .Select(p => mapper.Map<PermissionResponse>(p))
                        .ToList();

                    return new PermissionCategoryGroup(catGroup.Key, perms);
                })
                .ToList();

            result.Add(new PermissionModuleGroup(moduleGroup.Key, categories));
        }

        return result;
    }
}
