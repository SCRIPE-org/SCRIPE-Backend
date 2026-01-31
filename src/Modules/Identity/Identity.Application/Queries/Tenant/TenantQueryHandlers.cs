using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetTenantsQuery - with tenant access filtering
/// </summary>
public sealed class GetTenantsQueryHandler
    : IQueryHandler<GetTenantsQuery, PagedResult<TenantListResponse>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;

    public GetTenantsQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        IMapper mapper
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<TenantListResponse>>> Handle(
        GetTenantsQuery request,
        CancellationToken ct
    )
    {
        Guid? parentId = null;
        if (!string.IsNullOrEmpty(request.ParentTenantId))
        {
            parentId = _idEncryption.Decrypt(request.ParentTenantId);
        }

        // Get accessible tenant IDs based on user's scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.view", ct);

        var (items, totalCount) = await _tenantRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            parentId,
            request.Search,
            accessibleTenantIds,
            ct
        );

        var dtos = _mapper.Map<List<TenantListResponse>>(items);
        return new PagedResult<TenantListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

/// <summary>
/// Handler for GetTenantByIdQuery
/// </summary>
public sealed class GetTenantByIdQueryHandler : IQueryHandler<GetTenantByIdQuery, TenantResponse>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly IDataScopeService _dataScopeService;

    public GetTenantByIdQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        IDataScopeService dataScopeService
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result<TenantResponse>> Handle(
        GetTenantByIdQuery request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid tenant ID");
        }

        var tenant = await _tenantRepository.GetByIdAsync(
            id,
            ["ParentTenant", "ChildTenants", "AdminRoles"],
            ct
        );
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound("Tenant not found");
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.view", ct);
        if (accessibleTenantIds != null)
        {
            if (!accessibleTenantIds.Contains(tenant.Id))
            {
                return Error.NotFound("Tenant not found");
            }
        }

        return _mapper.Map<TenantResponse>(tenant);
    }
}

/// <summary>
/// Handler for GetTenantHierarchyQuery - with tenant access filtering
/// </summary>
public sealed class GetTenantHierarchyQueryHandler
    : IQueryHandler<GetTenantHierarchyQuery, List<TenantTreeNode>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;

    public GetTenantHierarchyQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        IMapper mapper
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
    }

    public async Task<Result<List<TenantTreeNode>>> Handle(
        GetTenantHierarchyQuery request,
        CancellationToken ct
    )
    {
        // Get accessible tenant IDs based on user's scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.view", ct);
        
        var allTenants = await _tenantRepository.GetAllAsync(ct);
        var activeTenants = allTenants.Where(t => !t.IsDeleted && t.IsActive).ToList();

        // SECURITY: Filter to only accessible tenants
        if (accessibleTenantIds != null)
        {
            activeTenants = activeTenants
                .Where(t => accessibleTenantIds.Contains(t.Id))
                .ToList();
        }

        Guid? rootId = null;
        if (!string.IsNullOrEmpty(request.RootTenantId))
        {
            rootId = _idEncryption.Decrypt(request.RootTenantId);
            
            // Verify user has access to the requested root
            if (accessibleTenantIds != null && !accessibleTenantIds.Contains(rootId.Value))
            {
                return Error.Forbidden("You don't have access to this tenant hierarchy");
            }
        }
        else if (_currentUser.TenantId.HasValue && !_currentUser.HasRole("SUPER_ADMIN"))
        {
            // Non-super admin without explicit root should see their own tenant as root
            rootId = _currentUser.TenantId.Value;
        }

        var rootTenants = activeTenants
            .Where(t => t.ParentTenantId == rootId)
            .OrderBy(t => t.Name)
            .ToList();

        // If user's tenant is the root and they want to see it, include it
        if (rootId.HasValue && !rootTenants.Any())
        {
            var rootTenant = activeTenants.FirstOrDefault(t => t.Id == rootId.Value);
            if (rootTenant != null)
            {
                return new List<TenantTreeNode> { BuildTreeNode(rootTenant, activeTenants) };
            }
        }

        return rootTenants.Select(t => BuildTreeNode(t, activeTenants)).ToList();
    }

    private TenantTreeNode BuildTreeNode(
        Identity.Domain.Entities.Tenant tenant,
        List<Identity.Domain.Entities.Tenant> allTenants
    )
    {
        var children = allTenants
            .Where(t => t.ParentTenantId == tenant.Id)
            .OrderBy(t => t.Name)
            .Select(t => BuildTreeNode(t, allTenants))
            .ToList();

        return _mapper.Map<TenantTreeNode>(tenant) with
        {
            Children = children,
        };
    }
}

