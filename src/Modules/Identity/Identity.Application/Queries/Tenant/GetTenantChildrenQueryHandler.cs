using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetTenantChildrenQuery - get direct children of a specific tenant
/// For /tenants/{id}/children tab - shows only DIRECT children of specified parent
/// Requires: tenants.view permission
/// </summary>
public sealed class GetTenantChildrenQueryHandler
    : IRequestHandler<GetTenantChildrenQuery, Result<List<TenantTreeNode>>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    public GetTenantChildrenQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        ISubscriptionStatusProvider subscriptionStatusProvider,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _subscriptionStatusProvider = subscriptionStatusProvider;
        _mapper = mapper;
        _l = localizer;
    }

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

        // Verify parent tenant exists
        var parentTenant = await _tenantRepository.GetByIdAsync(parentId, ct);
        if (parentTenant == null || parentTenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Get accessible tenant IDs based on user's scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.view",
            ct
        );

        // Verify user has access to parent tenant
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(parentId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant")); // Don't reveal existence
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
        var subscriptionStatuses = await _subscriptionStatusProvider.GetBatchSubscriptionStatusAsync(
            childGuids, ct);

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

