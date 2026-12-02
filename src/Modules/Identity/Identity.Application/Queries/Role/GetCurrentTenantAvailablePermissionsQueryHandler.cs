using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Permission;
using Identity.Application.Queries.Permission;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Handler for GetCurrentTenantAvailablePermissionsQuery - get permissions available for role assignment:
/// - Tenantless host (<c>TenantId == null &amp;&amp; !IsMembershipContext</c>): full catalog
/// - Tenant / drilled-in / membership context: tenant permission pool intersected with live enabled features, excluding <c>PlatformOnly</c>
/// </summary>
public sealed class GetCurrentTenantAvailablePermissionsQueryHandler
    : IRequestHandler<GetCurrentTenantAvailablePermissionsQuery, Result<List<PermissionResponse>>>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IPermissionCatalogCache? _permissionCatalog;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentTenantAvailablePermissionsQueryHandler"/>.
    /// </summary>
    /// <param name="permissionRepository">Repository for querying permission definitions.</param>
    /// <param name="tenantPermissionRepository">Repository for querying tenant-scoped permission pools.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="featureChecker">Live tenant feature flag evaluator.</param>
    /// <param name="permissionCatalog">In-memory permission definition catalog for multi-feature gates.</param>
    public GetCurrentTenantAvailablePermissionsQueryHandler(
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
    /// Handles <see cref="GetCurrentTenantAvailablePermissionsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<List<PermissionResponse>>> Handle(
        GetCurrentTenantAvailablePermissionsQuery request,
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

        var filteredPermissions =
            await PermissionCatalogTenantScopeHelper.FilterCatalogForCallerAsync(
                scopedCandidatePool,
                _currentUser,
                _featureChecker,
                _permissionCatalog,
                ct
            );

        var permissions = filteredPermissions.ToList();

        // Apply category filter if provided
        if (!string.IsNullOrEmpty(request.Category))
        {
            permissions = permissions
                .Where(p =>
                    p.Category != null
                    && p.Category.Equals(request.Category, StringComparison.OrdinalIgnoreCase)
                )
                .ToList();
        }

        // Map to response
        var result = permissions
            .Select(p => _mapper.Map<PermissionResponse>(p))
            .OrderBy(p => p.Category)
            .ThenBy(p => p.DisplayOrder)
            .ToList();

        return result;
    }
}
