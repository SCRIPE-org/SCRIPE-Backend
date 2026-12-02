using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetTenantChildrenQuery - get direct children of a specific tenant
/// For /tenants/{id}/children tab - shows only DIRECT children of specified parent
/// Requires: tenants.view_subTenants permission scoped to the requested tenant.
/// </summary>
public sealed class GetTenantChildrenQueryHandler
    : IRequestHandler<GetTenantChildrenQuery, Result<List<TenantTreeNode>>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetTenantChildrenQueryHandler"/>.
    /// </summary>
    /// <param name="tenantRepository">Repository for querying tenant aggregates and hierarchy relationships.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="subscriptionStatusProvider">Provider for checking tenant subscription status and grace phases.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetTenantChildrenQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _mapper = mapper;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetTenantChildrenQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<List<TenantTreeNode>>> Handle(
        GetTenantChildrenQuery request,
        CancellationToken ct
    )
    {
        // Decrypt parent tenant ID
        var parentIdDecrypted = _idEncryption.TryDecrypt(request.ParentTenantId);
        if (parentIdDecrypted is null || parentIdDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
            );
        }
        var parentId = parentIdDecrypted.Value;

        // The endpoint grants tenants.view_subTenants. Enforce that same permission's
        // tenant scope here; tenants.view may have a different override and must not
        // broaden or silently narrow this request. CanAccessTenant also prevents a
        // tenantless, non-protected admin from treating a null scope as global access.
        if (
            !_currentUser.HasPermission("tenants.view_subTenants")
            || !_currentUser.CanAccessTenant(parentId)
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.view_subTenants",
            ct
        );
        if (accessibleTenantIds is not null && !accessibleTenantIds.Contains(parentId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Verify parent tenant exists
        var parentTenant = await _tenantRepository.GetByIdAsync(parentId, ct);
        if (parentTenant == null || parentTenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Get all tenants
        var allTenants = await _tenantRepository.GetAllAsync(ct);
        var activeTenants = allTenants.Where(t => !t.IsDeleted && t.IsActive).ToList();

        // SECURITY: Filter to only accessible tenants
        if (accessibleTenantIds != null)
        {
            activeTenants = activeTenants.Where(t => accessibleTenantIds.Contains(t.Id)).ToList();
        }

        // Get ONLY direct children of the specified parent
        var children = activeTenants
            .Where(t => t.ParentTenantId == parentId)
            .OrderBy(t => t.Name)
            .ToList();

        // Apply search filter if provided
        if (!string.IsNullOrEmpty(request.Search))
        {
            var searchLower = request.Search.ToLower();
            children = children
                .Where(t =>
                    t.Name.ToLower().Contains(searchLower) || t.Code.ToLower().Contains(searchLower)
                )
                .ToList();
        }

        // Batch-fetch subscription statuses for children
        var childGuids = children.Select(t => t.Id).ToList();
        var subscriptionStatuses =
            await _subscriptionStatusProvider.GetBatchSubscriptionStatusAsync(childGuids, ct);

        // Map to tree nodes (without recursive children for performance)
        var result = children
            .Select(t =>
            {
                subscriptionStatuses.TryGetValue(t.Id, out var subStatus);
                return _mapper.Map<TenantTreeNode>(t) with
                {
                    Children = [], // Return flat list, frontend can expand as needed
                    SubscriptionStatus = subStatus,
                };
            })
            .ToList();

        return result;
    }
}
