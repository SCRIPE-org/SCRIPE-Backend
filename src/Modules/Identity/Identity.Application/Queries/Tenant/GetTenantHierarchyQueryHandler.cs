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
/// Handler for GetTenantHierarchyQuery - with tenant access filtering
/// </summary>
public sealed class GetTenantHierarchyQueryHandler
    : IRequestHandler<GetTenantHierarchyQuery, Result<List<TenantTreeNode>>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetTenantHierarchyQueryHandler"/>.
    /// </summary>
    /// <param name="tenantRepository">Repository for querying tenant aggregates and hierarchy relationships.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="subscriptionStatusProvider">Provider for checking tenant subscription status and grace phases.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetTenantHierarchyQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _mapper = mapper;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetTenantHierarchyQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="cancellationToken">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<List<TenantTreeNode>>> Handle(
        GetTenantHierarchyQuery request,
        CancellationToken cancellationToken
    )
    {
        if (
            !_currentUser.HasPermission("tenants.view")
            || (!_currentUser.IsSystemProtectedAdmin && !_currentUser.ClaimTenantId.HasValue)
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        // Get accessible tenant IDs based on user's scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.view",
            cancellationToken
        );

        var allTenants = await _tenantRepository.GetAllAsync(cancellationToken);
        var activeTenants = allTenants.Where(t => !t.IsDeleted && t.IsActive).ToList();

        // SECURITY: Filter to only accessible tenants
        if (accessibleTenantIds != null)
        {
            activeTenants = activeTenants.Where(t => accessibleTenantIds.Contains(t.Id)).ToList();
        }

        // Batch-fetch subscription statuses for all visible tenants
        var tenantGuids = activeTenants.Select(t => t.Id).ToList();
        var subscriptionStatuses =
            await _subscriptionStatusProvider.GetBatchSubscriptionStatusAsync(
                tenantGuids,
                cancellationToken
            );

        Guid? rootId = null;
        if (!string.IsNullOrEmpty(request.RootTenantId))
        {
            rootId = _idEncryption.TryDecrypt(request.RootTenantId);
            if (rootId is null)
            {
                return Error.Validation(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                );
            }

            if (!_currentUser.CanAccessTenant(rootId.Value))
            {
                return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
            }

            // Verify user has access to the requested root
            if (accessibleTenantIds != null && !accessibleTenantIds.Contains(rootId.Value))
            {
                return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
            }
        }
        else if (_currentUser.TenantId.HasValue && !_currentUser.IsSystemProtectedAdmin)
        {
            // Non-super admin without explicit root should see their own tenant as root
            rootId = _currentUser.TenantId.Value;
        }

        var rootTenants = activeTenants
            .Where(t => t.ParentTenantId == rootId)
            .OrderBy(t => t.Name)
            .ToList();

        // If user's tenant is the root and they want to see it, include it
        if (rootId.HasValue && rootTenants.Count == 0)
        {
            var rootTenant = activeTenants.FirstOrDefault(t => t.Id == rootId.Value);
            if (rootTenant != null)
            {
                return new List<TenantTreeNode>
                {
                    BuildTreeNode(rootTenant, activeTenants, subscriptionStatuses),
                };
            }
        }

        return rootTenants
            .Select(t => BuildTreeNode(t, activeTenants, subscriptionStatuses))
            .ToList();
    }

    private TenantTreeNode BuildTreeNode(
        Identity.Domain.Entities.Tenant tenant,
        List<Identity.Domain.Entities.Tenant> allTenants,
        Dictionary<Guid, string> subscriptionStatuses
    )
    {
        var children = allTenants
            .Where(t => t.ParentTenantId == tenant.Id)
            .OrderBy(t => t.Name)
            .Select(t => BuildTreeNode(t, allTenants, subscriptionStatuses))
            .ToList();

        subscriptionStatuses.TryGetValue(tenant.Id, out var subStatus);

        return _mapper.Map<TenantTreeNode>(tenant) with
        {
            Children = children,
            SubscriptionStatus = subStatus,
        };
    }
}
