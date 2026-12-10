using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Permission;
using Identity.Application.Queries.Permission;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Handler for GetCurrentTenantAvailablePermissionsGroupedQuery.
/// Returns permissions grouped by Module → Category:
/// - Tenantless host (<c>TenantId == null &amp;&amp; !IsMembershipContext</c>): full catalog
/// - Tenant / drilled-in / membership context: tenant permission pool intersected with live enabled features, excluding <c>PlatformOnly</c>
/// Used by the Role Detail page. Eliminates all client-side grouping.
/// </summary>
public sealed class GetCurrentTenantAvailablePermissionsGroupedQueryHandler
    : IRequestHandler<
        GetCurrentTenantAvailablePermissionsGroupedQuery,
        Result<List<PermissionModuleGroup>>
    >
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IPermissionCatalogCache? _permissionCatalog;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentTenantAvailablePermissionsGroupedQueryHandler"/>.
    /// </summary>
    /// <param name="permissionRepository">Repository for querying permission definitions.</param>
    /// <param name="tenantPermissionRepository">Repository for querying tenant-scoped permission pools.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="featureChecker">Live tenant feature flag evaluator.</param>
    /// <param name="permissionCatalog">In-memory permission definition catalog for multi-feature gates.</param>
    public GetCurrentTenantAvailablePermissionsGroupedQueryHandler(
        IPermissionRepository permissionRepository,
        ITenantPermissionRepository tenantPermissionRepository,
        ICurrentUser currentUser,
        IMapper mapper,
        IFeatureChecker? featureChecker = null,
        IPermissionCatalogCache? permissionCatalog = null
    )
    {
        _permissionRepository = permissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _currentUser = currentUser;
        _mapper = mapper;
        _featureChecker = featureChecker;
        _permissionCatalog = permissionCatalog;
    }

    /// <summary>
    /// Handles <see cref="GetCurrentTenantAvailablePermissionsGroupedQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<List<PermissionModuleGroup>>> Handle(
        GetCurrentTenantAvailablePermissionsGroupedQuery request,
        CancellationToken ct
    )
    {
        var allPermissions = await _permissionRepository.GetAllAsync(ct);

        IEnumerable<Identity.Domain.Entities.Permission> scopedCandidatePool;
        if (
            !PermissionCatalogTenantScopeHelper.TryResolveTenantFilterContext(
                _currentUser,
                out var activeTenantId
            )
        )
        {
            scopedCandidatePool = allPermissions;
        }
        else if (activeTenantId is null)
        {
            scopedCandidatePool = [];
        }
        else
        {
            var permissionIds = await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(
                activeTenantId.Value,
                ct
            );
            var permissionIdSet = permissionIds.ToHashSet();
            scopedCandidatePool = allPermissions.Where(p => permissionIdSet.Contains(p.Id));
        }

        IEnumerable<Identity.Domain.Entities.Permission> permissions =
            await PermissionCatalogTenantScopeHelper.FilterCatalogForCallerAsync(
                scopedCandidatePool,
                _currentUser,
                _featureChecker,
                _permissionCatalog,
                ct
            );

        // Apply optional search filter
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var q = request.Search.Trim();
            permissions = permissions.Where(p =>
                (p.Resource?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
                || (p.Action?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
                || (p.NameEn?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
                || (p.DescriptionEn?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
            );
        }

        // Delegate to shared grouping utility
        return GetGroupedPermissionsQueryHandler.BuildModuleGroups(
            permissions,
            _mapper,
            _permissionCatalog
        );
    }
}
