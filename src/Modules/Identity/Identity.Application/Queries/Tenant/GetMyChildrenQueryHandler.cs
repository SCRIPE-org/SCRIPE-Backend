using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetMyChildrenQuery - get direct children of current user's tenant
/// For /tenants page - shows only MY direct children (not my own tenant)
/// Requires: tenants.view permission
/// </summary>
public sealed class GetMyChildrenQueryHandler
    : IQueryHandler<GetMyChildrenQuery, List<TenantTreeNode>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;

    public GetMyChildrenQueryHandler(
        ITenantRepository tenantRepository,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        IMapper mapper
    )
    {
        _tenantRepository = tenantRepository;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
    }

    public async Task<Result<List<TenantTreeNode>>> Handle(
        GetMyChildrenQuery request,
        CancellationToken ct
    )
    {
        // Get accessible tenant IDs based on user's scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.view", ct);
        
        // Get all tenants
        var allTenants = await _tenantRepository.GetAllAsync(ct);
        var activeTenants = allTenants.Where(t => !t.IsDeleted && t.IsActive).ToList();

        // SECURITY: Filter to only accessible tenants
        var accessibleTenants = activeTenants;
        if (accessibleTenantIds != null)
        {
            accessibleTenants = activeTenants
                .Where(t => accessibleTenantIds.Contains(t.Id))
                .ToList();
        }

        // Get ONLY direct children of current user's tenant
        // System admins (TenantId = null) see root tenants (ParentTenantId = null)
        var myTenantId = _currentUser.TenantId;
        
        var directChildren = accessibleTenants
            .Where(t => t.ParentTenantId == myTenantId)
            .OrderBy(t => t.Name)
            .ToList();

        // Apply search filter if provided (only affects root level)
        if (!string.IsNullOrEmpty(request.Search))
        {
            var searchLower = request.Search.ToLower();
            directChildren = directChildren
                .Where(t => t.Name.ToLower().Contains(searchLower) || 
                            t.Code.ToLower().Contains(searchLower))
                .ToList();
        }

        // Build accessible tenant lookup for recursive building
        var accessibleTenantSet = accessibleTenants.ToHashSet();
        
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
            
            return node with { Children = children };
        }

        // Build full tree for each direct child
        var result = directChildren.Select(BuildTreeNode).ToList();

        return result;
    }
}
