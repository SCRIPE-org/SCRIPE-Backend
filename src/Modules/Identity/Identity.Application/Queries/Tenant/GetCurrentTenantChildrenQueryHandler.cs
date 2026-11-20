using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetCurrentTenantChildrenQuery - get direct children of current user's tenant (with recursive tree).
/// For /tenants page - shows current tenant's direct children and their descendants.
/// Super Admins see all root tenants with full tree.
/// Tenant Admins see their subtree (direct children with full descendants).
/// Requires: tenants.view permission.
/// </summary>
public sealed class GetCurrentTenantChildrenQueryHandler
    : IRequestHandler<GetCurrentTenantChildrenQuery, Result<PagedResult<TenantTreeNode>>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentTenantChildrenQueryHandler"/>.
    /// </summary>
    /// <param name="tenantRepository">Repository for querying tenant aggregates and hierarchy relationships.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="subscriptionStatusProvider">Provider for checking tenant subscription status and grace phases.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetCurrentTenantChildrenQueryHandler(
        ITenantRepository tenantRepository,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _mapper = mapper;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetCurrentTenantChildrenQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<PagedResult<TenantTreeNode>>> Handle(
        GetCurrentTenantChildrenQuery request,
        CancellationToken ct
    )
    {
        if (
            !_currentUser.HasPermission("tenants.view")
            || (!_currentUser.IsSystemProtectedAdmin && !_currentUser.ClaimTenantId.HasValue)
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        // Get all active tenants from the database
        var allTenants = await _tenantRepository.GetAllAsync(ct);
        var activeTenants = allTenants.Where(t => !t.IsDeleted && t.IsActive).ToList();

        // Determine the "root" for this query:
        // - Super Admin (no tenant): sees ROOT tenants (ParentTenantId = null)
        // - Tenant Admin: sees children of their tenant (Context or Home)
        // TenantId already returns ContextTenantId if set, otherwise ClaimTenantId
        var myTenantId = _currentUser.TenantId;

        // SECURITY: Use DataScopeService for proper scope-aware filtering
        // This respects permission scope overrides (e.g., all_tenants for custom roles)
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.view",
            ct
        );

        IEnumerable<Identity.Domain.Entities.Tenant> accessibleTenants;

        if (accessibleTenantIds == null)
        {
            // null = all tenants accessible (super admin or all_tenants scope)
            accessibleTenants = activeTenants;
        }
        else if (accessibleTenantIds.Count == 0)
        {
            // Empty = no access
            return new PagedResult<TenantTreeNode>(
                new List<TenantTreeNode>(),
                0,
                request.Page,
                request.PageSize
            );
        }
        else
        {
            // Specific tenant IDs
            var idSet = accessibleTenantIds.ToHashSet();
            accessibleTenants = activeTenants.Where(t => idSet.Contains(t.Id));
        }

        // Batch-fetch subscription statuses for all visible tenants
        var tenantGuids = accessibleTenants.Select(t => t.Id).ToList();
        var subscriptionStatuses =
            await _subscriptionStatusProvider.GetBatchSubscriptionStatusAsync(tenantGuids, ct);

        // Get DIRECT children of the current context (or root tenants for Super Admin)
        var directChildren = accessibleTenants
            .Where(t => t.ParentTenantId == myTenantId)
            .OrderBy(t => t.Name)
            .ToList();

        // Apply search filter if provided (only affects direct children level)
        if (!string.IsNullOrEmpty(request.Search))
        {
            var searchLower = request.Search.ToLower();
            directChildren = directChildren
                .Where(t =>
                    t.Name.ToLower().Contains(searchLower) || t.Code.ToLower().Contains(searchLower)
                )
                .ToList();
        }

        // Helper function to recursively build tree
        TenantTreeNode BuildTreeNode(Identity.Domain.Entities.Tenant tenant)
        {
            var node = _mapper.Map<TenantTreeNode>(tenant);

            // Find children that are accessible
            var children = accessibleTenants
                .Where(t => t.ParentTenantId == tenant.Id)
                .OrderBy(t => t.Name)
                .Select(BuildTreeNode)
                .ToList();

            subscriptionStatuses.TryGetValue(tenant.Id, out var subStatus);

            return node with
            {
                Children = children,
                SubscriptionStatus = subStatus,
            };
        }

        var totalCount = directChildren.Count;

        var paginatedChildren = directChildren
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToList();

        // Build full tree for each direct child
        var items = paginatedChildren.Select(BuildTreeNode).ToList();

        return new PagedResult<TenantTreeNode>(items, totalCount, request.Page, request.PageSize);
    }
}
