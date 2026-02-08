using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetMyChildrenQuery - get direct children of current user's tenant (with recursive tree).
/// For /tenants page - shows MY direct children and their descendants.
/// Super Admins see all root tenants with full tree.
/// Tenant Admins see their subtree (direct children with full descendants).
/// Requires: tenants.view permission.
/// </summary>
public sealed class GetMyChildrenQueryHandler
    : IQueryHandler<GetMyChildrenQuery, List<TenantTreeNode>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantHierarchyService _tenantHierarchyService;
    private readonly IMapper _mapper;

    public GetMyChildrenQueryHandler(
        ITenantRepository tenantRepository,
        ICurrentUser currentUser,
        ITenantHierarchyService tenantHierarchyService,
        IMapper mapper
    )
    {
        _tenantRepository = tenantRepository;
        _currentUser = currentUser;
        _tenantHierarchyService = tenantHierarchyService;
        _mapper = mapper;
    }

    public async Task<Result<List<TenantTreeNode>>> Handle(
        GetMyChildrenQuery request,
        CancellationToken ct
    )
    {
        // Get all active tenants from the database
        var allTenants = await _tenantRepository.GetAllAsync(ct);
        var activeTenants = allTenants.Where(t => !t.IsDeleted && t.IsActive).ToList();

        // Determine the "root" for this query: 
        // - Super Admin (no tenant): sees ROOT tenants (ParentTenantId = null)
        // - Tenant Admin: sees children of their tenant (Context or Home)
        // TenantId already returns ContextTenantId if set, otherwise ClaimTenantId
        var myTenantId = _currentUser.TenantId;

        // SECURITY: Build accessible tenant set based on hierarchy
        HashSet<Guid> accessibleTenantIds;
        
        if (_currentUser.IsSuperAdmin && !myTenantId.HasValue)
        {
            // Super Admin without context: sees EVERYTHING
            accessibleTenantIds = activeTenants.Select(t => t.Id).ToHashSet();
        }
        else if (myTenantId.HasValue)
        {
            // Tenant Admin (or Super Admin drilled into context): sees their subtree
            var descendantIds = await _tenantHierarchyService.GetDescendantIdsAsync(myTenantId.Value, ct);
            accessibleTenantIds = new HashSet<Guid>(descendantIds) { myTenantId.Value };
        }
        else
        {
            // Safety fallback: no access
            return new List<TenantTreeNode>();
        }

        // Filter to only accessible tenants
        var accessibleTenants = activeTenants
            .Where(t => accessibleTenantIds.Contains(t.Id))
            .ToList();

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
                .Where(t => t.Name.ToLower().Contains(searchLower) || 
                            t.Code.ToLower().Contains(searchLower))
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
            
            return node with { Children = children };
        }

        // Build full tree for each direct child
        var result = directChildren.Select(BuildTreeNode).ToList();

        return result;
    }
}
