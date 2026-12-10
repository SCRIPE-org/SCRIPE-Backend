using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Handler for GetGroupedPermissionsQuery.
/// Returns permissions from the catalog grouped by Module → Category (backend side):
/// full catalog for tenantless host callers, and live feature-filtered non-platform
/// permissions for tenant or standing-membership callers.
/// </summary>
public sealed class GetGroupedPermissionsQueryHandler
    : IRequestHandler<GetGroupedPermissionsQuery, Result<List<PermissionModuleGroup>>>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly IMapper _mapper;
    private readonly ICurrentUser? _currentUser;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IPermissionCatalogCache? _permissionCatalog;

    /// <summary>
    /// Initializes a new instance of <see cref="GetGroupedPermissionsQueryHandler"/>.
    /// </summary>
    /// <param name="permissionRepository">Repository for querying permission definitions.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="featureChecker">Live tenant feature flag evaluator.</param>
    /// <param name="permissionCatalog">In-memory permission definition catalog for multi-feature gates.</param>
    public GetGroupedPermissionsQueryHandler(
        IPermissionRepository permissionRepository,
        IMapper mapper,
        ICurrentUser? currentUser = null,
        IFeatureChecker? featureChecker = null,
        IPermissionCatalogCache? permissionCatalog = null
    )
    {
        _permissionRepository = permissionRepository;
        _mapper = mapper;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _permissionCatalog = permissionCatalog;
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

        var scoped = await PermissionCatalogTenantScopeHelper.FilterCatalogForCallerAsync(
            allPermissions,
            _currentUser,
            _featureChecker,
            _permissionCatalog,
            ct
        );

        IEnumerable<Identity.Domain.Entities.Permission> filtered = scoped;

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

        return BuildModuleGroups(filtered, _mapper, _permissionCatalog);
    }

    // ── Shared grouping logic (used by other handlers too) ─────────────────────
    internal static List<PermissionModuleGroup> BuildModuleGroups(
        IEnumerable<Identity.Domain.Entities.Permission> permissions,
        IMapper mapper,
        IPermissionCatalogCache? permissionCatalog = null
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
                        .Select(p =>
                        {
                            var dto = mapper.Map<PermissionResponse>(p);
                            var supportedScopes = permissionCatalog
                                ?.GetByCode(dto.Code)
                                ?.SupportedRecordScopes;
                            return supportedScopes is not null
                                ? dto with
                                {
                                    SupportedRecordScopes = supportedScopes,
                                }
                                : dto;
                        })
                        .ToList();

                    return new PermissionCategoryGroup(catGroup.Key, perms);
                })
                .ToList();

            result.Add(new PermissionModuleGroup(moduleGroup.Key, categories));
        }

        return result;
    }
}
