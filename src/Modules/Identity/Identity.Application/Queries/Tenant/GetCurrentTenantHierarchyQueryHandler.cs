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
/// Handler for GetCurrentTenantHierarchyQuery
/// Returns the current user's tenant AND all children tenants
/// For Admin Transfer dialog - enables transferring to own tenant or any descendant
/// System admins get a "System" pseudo-tenant with null ID
/// </summary>
public sealed class GetCurrentTenantHierarchyQueryHandler
    : IRequestHandler<GetCurrentTenantHierarchyQuery, Result<List<TenantTreeNode>>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentTenantHierarchyQueryHandler"/>.
    /// </summary>
    /// <param name="tenantRepository">Repository for querying tenant aggregates and hierarchy relationships.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetCurrentTenantHierarchyQueryHandler(
        ITenantRepository tenantRepository,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetCurrentTenantHierarchyQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<List<TenantTreeNode>>> Handle(
        GetCurrentTenantHierarchyQuery request,
        CancellationToken ct
    )
    {
        if (
            !_currentUser.HasPermission("admins.transfer")
            || (!_currentUser.IsSystemProtectedAdmin && !_currentUser.ClaimTenantId.HasValue)
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        var result = new List<TenantTreeNode>();
        var myTenantId = _currentUser.TenantId;
        var isSuperAdmin = _currentUser.IsSystemProtectedAdmin;
        // For System Protected Admin (no tenant), add "System" pseudo-tenant
        if (myTenantId == null && isSuperAdmin)
        {
            result.Add(
                new TenantTreeNode
                {
                    Id = null, // null = System (Super Admin scope)
                    Name = "System",
                    Code = "SYSTEM",
                    Level = 0,
                    IsActive = true,
                    Description = "System-level administration (Super Admin)",
                    ParentId = null,
                    Children = [],
                }
            );
        }

        // Get accessible tenant IDs based on user's scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.transfer",
            ct
        );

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

        // Include current user's own tenant (if they have one)
        Identity.Domain.Entities.Tenant? myTenant = null;
        if (myTenantId != null)
        {
            myTenant = accessibleTenants.FirstOrDefault(t => t.Id == myTenantId);
        }

        // Get ALL descendants of current user's tenant (or root tenants for system admin)
        var descendants = accessibleTenants
            .Where(t =>
                myTenantId == null
                    ? t.ParentTenantId == null // System admin: get root tenants
                    : t.ParentTenantId == myTenantId
                        || IsDescendantOf(t, myTenantId.Value, accessibleTenants)
            )
            .OrderBy(t => t.Name)
            .ToList();

        // Apply search filter if provided
        if (!string.IsNullOrEmpty(request.Search))
        {
            var searchLower = request.Search.ToLower();
            descendants = descendants
                .Where(t =>
                    t.Name.ToLower().Contains(searchLower) || t.Code.ToLower().Contains(searchLower)
                )
                .ToList();
        }

        // Add my own tenant first (if exists)
        if (myTenant != null)
        {
            // Apply search filter to own tenant as well
            if (
                string.IsNullOrEmpty(request.Search)
                || myTenant.Name.ToLower().Contains(request.Search.ToLower())
                || myTenant.Code.ToLower().Contains(request.Search.ToLower())
            )
            {
                var myTenantNode = _mapper.Map<TenantTreeNode>(myTenant);
                result.Add(myTenantNode with { Children = [] }); // Flatten, no nested children
            }
        }

        // Add all descendants as flat list
        foreach (var tenant in descendants)
        {
            var node = _mapper.Map<TenantTreeNode>(tenant);
            result.Add(node with { Children = [] }); // Flatten, no nested children
        }

        return result;
    }

    /// <summary>
    /// Check if a tenant is a descendant of the given ancestor
    /// </summary>
    private bool IsDescendantOf(
        Identity.Domain.Entities.Tenant tenant,
        Guid ancestorId,
        List<Identity.Domain.Entities.Tenant> allTenants
    )
    {
        var current = tenant;
        while (current.ParentTenantId != null)
        {
            if (current.ParentTenantId == ancestorId)
                return true;

            current = allTenants.FirstOrDefault(t => t.Id == current.ParentTenantId);
            if (current == null)
                break;
        }
        return false;
    }
}
