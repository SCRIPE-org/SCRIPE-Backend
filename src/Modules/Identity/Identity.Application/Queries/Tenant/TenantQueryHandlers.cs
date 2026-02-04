using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Permission;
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

/// <summary>
/// Handler for GetTenantAdminsQuery - drill-down to view admins of a specific tenant
/// Requires: tenants.view_admins permission
/// </summary>
public sealed class GetTenantAdminsQueryHandler
    : IQueryHandler<GetTenantAdminsQuery, PagedResult<Identity.Application.DTOs.Admin.AdminListResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;

    public GetTenantAdminsQueryHandler(
        IAdminRepository adminRepository,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        IMapper mapper
    )
    {
        _adminRepository = adminRepository;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<Identity.Application.DTOs.Admin.AdminListResponse>>> Handle(
        GetTenantAdminsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
        {
            return Error.NotFound("Invalid tenant ID");
        }

        // Verify tenant exists
        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound("Tenant not found");
        }

        // Validate Data Scope - must have access to this tenant
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.view_admins", ct);
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId))
        {
            return Error.NotFound("Tenant not found"); // Don't reveal existence
        }

        // Get admins for this specific tenant by passing single tenant ID as list
        var (items, totalCount) = await _adminRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            null,          // isActive - don't filter by status
            [tenantId],    // Filter to this specific tenant only
            false,         // Not system admins only
            ct
        );

        var dtos = _mapper.Map<List<Identity.Application.DTOs.Admin.AdminListResponse>>(items);
        return new PagedResult<Identity.Application.DTOs.Admin.AdminListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

/// <summary>
/// Handler for GetTenantRolesQuery - drill-down to view roles of a specific tenant
/// Requires: tenants.view_roles permission
/// </summary>
public sealed class GetTenantRolesQueryHandler
    : IQueryHandler<GetTenantRolesQuery, PagedResult<Identity.Application.DTOs.Role.RoleListResponse>>
{
    private readonly IRoleRepository _roleRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;

    public GetTenantRolesQueryHandler(
        IRoleRepository roleRepository,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        IMapper mapper
    )
    {
        _roleRepository = roleRepository;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<Identity.Application.DTOs.Role.RoleListResponse>>> Handle(
        GetTenantRolesQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
        {
            return Error.NotFound("Invalid tenant ID");
        }

        // Verify tenant exists
        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound("Tenant not found");
        }

        // Validate Data Scope - must have access to this tenant
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.view_roles", ct);
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId))
        {
            return Error.NotFound("Tenant not found"); // Don't reveal existence
        }

        // Get roles for this specific tenant
        var (items, totalCount) = await _roleRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            tenantId,       // Filter to this specific tenant
            request.Search,
            [tenantId],     // Also pass as accessible tenant to satisfy data scope validation
            ct
        );

        var dtos = _mapper.Map<List<Identity.Application.DTOs.Role.RoleListResponse>>(items);
        return new PagedResult<Identity.Application.DTOs.Role.RoleListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

/// <summary>
/// Handler for GetTenantStatsQuery - get dashboard statistics for a tenant
/// Requires: tenants.view permission
/// </summary>
public sealed class GetTenantStatsQueryHandler
    : IQueryHandler<GetTenantStatsQuery, TenantStatsResponse>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;

    public GetTenantStatsQueryHandler(
        ITenantRepository tenantRepository,
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService
    )
    {
        _tenantRepository = tenantRepository;
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result<TenantStatsResponse>> Handle(
        GetTenantStatsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
        {
            return Error.NotFound("Invalid tenant ID");
        }

        // Verify tenant exists
        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound("Tenant not found");
        }

        // Validate Data Scope - must have access to this tenant
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.view", ct);
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId))
        {
            return Error.NotFound("Tenant not found"); // Don't reveal existence
        }

        // Fetch counts sequentially (DbContext is not thread-safe, cannot use Task.WhenAll)
        var adminsCount = await _adminRepository.CountByTenantIdAsync(tenantId, ct);
        var rolesCount = await _roleRepository.CountByTenantIdAsync(tenantId, ct);
        var subTenantsCount = await _tenantRepository.CountChildrenAsync(tenantId, ct);
        var permissionsCount = await _tenantRepository.CountAvailablePermissionsAsync(tenantId, ct);

        return new TenantStatsResponse
        {
            AdminsCount = adminsCount,
            RolesCount = rolesCount,
            SubTenantsCount = subTenantsCount,
            PermissionsCount = permissionsCount
        };
    }
}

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

/// <summary>
/// Handler for GetTenantChildrenQuery - get direct children of a specific tenant
/// For /tenants/{id}/children tab - shows only DIRECT children of specified parent
/// Requires: tenants.view permission
/// </summary>
public sealed class GetTenantChildrenQueryHandler
    : IQueryHandler<GetTenantChildrenQuery, List<TenantTreeNode>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;

    public GetTenantChildrenQueryHandler(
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

    public async Task<Result<List<TenantTreeNode>>> Handle(
        GetTenantChildrenQuery request,
        CancellationToken ct
    )
    {
        // Decrypt parent tenant ID
        var parentId = _idEncryption.Decrypt(request.ParentTenantId);
        if (parentId == Guid.Empty)
        {
            return Error.NotFound("Invalid parent tenant ID");
        }

        // Verify parent tenant exists
        var parentTenant = await _tenantRepository.GetByIdAsync(parentId, ct);
        if (parentTenant == null || parentTenant.IsDeleted)
        {
            return Error.NotFound("Parent tenant not found");
        }

        // Get accessible tenant IDs based on user's scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.view", ct);
        
        // Verify user has access to parent tenant
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(parentId))
        {
            return Error.NotFound("Parent tenant not found"); // Don't reveal existence
        }

        // Get all tenants
        var allTenants = await _tenantRepository.GetAllAsync(ct);
        var activeTenants = allTenants.Where(t => !t.IsDeleted && t.IsActive).ToList();

        // SECURITY: Filter to only accessible tenants
        if (accessibleTenantIds != null)
        {
            activeTenants = activeTenants
                .Where(t => accessibleTenantIds.Contains(t.Id))
                .ToList();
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
                .Where(t => t.Name.ToLower().Contains(searchLower) || 
                            t.Code.ToLower().Contains(searchLower))
                .ToList();
        }

        // Map to tree nodes (without recursive children for performance)
        var result = children.Select(t => _mapper.Map<TenantTreeNode>(t) with
        {
            Children = [] // Return flat list, frontend can expand as needed
        }).ToList();

        return result;
    }
}

/// <summary>
/// Handler for GetTenantSettingsQuery - get settings for a specific tenant
/// Requires: tenants.view permission
/// </summary>
public sealed class GetTenantSettingsQueryHandler
    : IQueryHandler<GetTenantSettingsQuery, TenantSettingsResponse>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;

    public GetTenantSettingsQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result<TenantSettingsResponse>> Handle(
        GetTenantSettingsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
        {
            return Error.NotFound("Invalid tenant ID");
        }

        // Verify tenant exists
        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ["Settings"], ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound("Tenant not found");
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.view", ct);
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId))
        {
            return Error.NotFound("Tenant not found");
        }

        // Return settings (or defaults if none exist)
        var settings = tenant.Settings;
        return new TenantSettingsResponse
        {
            MaxAdmins = settings?.MaxAdmins ?? -1,
            MaxRoles = settings?.MaxRoles ?? -1,
            MaxSubTenants = settings?.MaxSubTenants ?? -1,
            PasswordMinLength = settings?.PasswordMinLength ?? 8,
            PasswordRequireUppercase = settings?.PasswordRequireUppercase ?? true,
            PasswordRequireNumber = settings?.PasswordRequireNumber ?? true,
            PasswordRequireSpecial = settings?.PasswordRequireSpecial ?? false,
            PasswordExpiryDays = settings?.PasswordExpiryDays,
            LoginLockoutThreshold = settings?.LoginLockoutThreshold ?? 5,
            LoginLockoutMinutes = settings?.LoginLockoutMinutes ?? 15,
            Require2FA = settings?.Require2FA ?? false,
            AuditRetentionDays = settings?.AuditRetentionDays ?? 90,
            AuditEnabled = settings?.AuditEnabled ?? true,
            LogoUrl = settings?.LogoUrl,
            PrimaryColor = settings?.PrimaryColor,
            CompanyName = settings?.CompanyName
        };
    }
}

/// <summary>
/// Handler for UpdateTenantSettingsCommand - update settings for a specific tenant
/// Requires: tenants.update permission
/// </summary>
public sealed class UpdateTenantSettingsCommandHandler
    : Core.Application.Messaging.ICommandHandler<UpdateTenantSettingsCommand>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly Core.Domain.Abstractions.IUnitOfWork _unitOfWork;

    public UpdateTenantSettingsCommandHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        Core.Domain.Abstractions.IUnitOfWork unitOfWork
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(
        UpdateTenantSettingsCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
        {
            return Error.NotFound("Invalid tenant ID");
        }

        // Verify tenant exists
        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ["Settings"], ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound("Tenant not found");
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.update", ct);
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId))
        {
            return Error.NotFound("Tenant not found");
        }

        // Create or update settings
        var settings = tenant.Settings ?? new Identity.Domain.Entities.TenantSettings { TenantId = tenantId };
        
        // Apply updates (only if value provided)
        if (request.MaxAdmins.HasValue) settings.MaxAdmins = request.MaxAdmins.Value;
        if (request.MaxRoles.HasValue) settings.MaxRoles = request.MaxRoles.Value;
        if (request.MaxSubTenants.HasValue) settings.MaxSubTenants = request.MaxSubTenants.Value;
        if (request.PasswordMinLength.HasValue) settings.PasswordMinLength = request.PasswordMinLength.Value;
        if (request.PasswordRequireUppercase.HasValue) settings.PasswordRequireUppercase = request.PasswordRequireUppercase.Value;
        if (request.PasswordRequireNumber.HasValue) settings.PasswordRequireNumber = request.PasswordRequireNumber.Value;
        if (request.PasswordRequireSpecial.HasValue) settings.PasswordRequireSpecial = request.PasswordRequireSpecial.Value;
        if (request.PasswordExpiryDays.HasValue) settings.PasswordExpiryDays = request.PasswordExpiryDays.Value;
        if (request.LoginLockoutThreshold.HasValue) settings.LoginLockoutThreshold = request.LoginLockoutThreshold.Value;
        if (request.LoginLockoutMinutes.HasValue) settings.LoginLockoutMinutes = request.LoginLockoutMinutes.Value;
        if (request.Require2FA.HasValue) settings.Require2FA = request.Require2FA.Value;
        if (request.AuditRetentionDays.HasValue) settings.AuditRetentionDays = request.AuditRetentionDays.Value;
        if (request.AuditEnabled.HasValue) settings.AuditEnabled = request.AuditEnabled.Value;
        if (request.LogoUrl != null) settings.LogoUrl = request.LogoUrl;
        if (request.PrimaryColor != null) settings.PrimaryColor = request.PrimaryColor;
        if (request.CompanyName != null) settings.CompanyName = request.CompanyName;

        tenant.Settings = settings;
        _tenantRepository.Update(tenant);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

/// <summary>
/// Handler for GetMyTenantSettingsQuery - get settings for current user's tenant
/// Requires: tenant_settings.view permission
/// </summary>
public sealed class GetMyTenantSettingsQueryHandler
    : IQueryHandler<GetMyTenantSettingsQuery, TenantSettingsResponse>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICurrentUser _currentUser;

    public GetMyTenantSettingsQueryHandler(
        ITenantRepository tenantRepository,
        ICurrentUser currentUser
    )
    {
        _tenantRepository = tenantRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<TenantSettingsResponse>> Handle(
        GetMyTenantSettingsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Validation("System administrators do not have tenant settings. Please select a specific tenant.");
        }

        // Fetch tenant with settings and parent settings (for inheritance)
        var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ["Settings", "ParentTenant.Settings"], ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound("Tenant not found");
        }

        // Get effective settings (with inheritance)
        var settings = GetEffectiveSettings(tenant);
        
        return new TenantSettingsResponse
        {
            MaxAdmins = settings?.MaxAdmins ?? -1,
            MaxRoles = settings?.MaxRoles ?? -1,
            MaxSubTenants = settings?.MaxSubTenants ?? -1,
            PasswordMinLength = settings?.PasswordMinLength ?? 8,
            PasswordRequireUppercase = settings?.PasswordRequireUppercase ?? true,
            PasswordRequireNumber = settings?.PasswordRequireNumber ?? true,
            PasswordRequireSpecial = settings?.PasswordRequireSpecial ?? false,
            PasswordExpiryDays = settings?.PasswordExpiryDays,
            LoginLockoutThreshold = settings?.LoginLockoutThreshold ?? 5,
            LoginLockoutMinutes = settings?.LoginLockoutMinutes ?? 15,
            Require2FA = settings?.Require2FA ?? false,
            AuditRetentionDays = settings?.AuditRetentionDays ?? 90,
            AuditEnabled = settings?.AuditEnabled ?? true,
            LogoUrl = settings?.LogoUrl,
            PrimaryColor = settings?.PrimaryColor,
            CompanyName = settings?.CompanyName
        };
    }

    private static Identity.Domain.Entities.TenantSettings? GetEffectiveSettings(Identity.Domain.Entities.Tenant tenant)
    {
        // If tenant has own settings, use them
        if (tenant.Settings != null)
            return tenant.Settings;
            
        // Otherwise inherit from parent
        if (tenant.ParentTenant?.Settings != null)
            return tenant.ParentTenant.Settings;
            
        return null;
    }
}

/// <summary>
/// Handler for UpdateMyTenantSettingsCommand - update settings for current user's tenant
/// Requires: tenant_settings.update permission
/// </summary>
public sealed class UpdateMyTenantSettingsCommandHandler
    : Core.Application.Messaging.ICommandHandler<UpdateMyTenantSettingsCommand>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICurrentUser _currentUser;
    private readonly Core.Domain.Abstractions.IUnitOfWork _unitOfWork;

    public UpdateMyTenantSettingsCommandHandler(
        ITenantRepository tenantRepository,
        ICurrentUser currentUser,
        Core.Domain.Abstractions.IUnitOfWork unitOfWork
    )
    {
        _tenantRepository = tenantRepository;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(
        UpdateMyTenantSettingsCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Validation("System administrators do not have tenant settings. Use the tenant management page to configure specific tenant settings.");
        }

        // Fetch tenant with settings
        var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ["Settings"], ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound("Tenant not found");
        }

        // Create settings if none exist
        var settings = tenant.Settings ?? new Identity.Domain.Entities.TenantSettings
        {
            TenantId = tenantId.Value
        };

        // Apply updates (only if value provided)
        if (request.MaxAdmins.HasValue) settings.MaxAdmins = request.MaxAdmins.Value;
        if (request.MaxRoles.HasValue) settings.MaxRoles = request.MaxRoles.Value;
        if (request.MaxSubTenants.HasValue) settings.MaxSubTenants = request.MaxSubTenants.Value;
        if (request.PasswordMinLength.HasValue) settings.PasswordMinLength = request.PasswordMinLength.Value;
        if (request.PasswordRequireUppercase.HasValue) settings.PasswordRequireUppercase = request.PasswordRequireUppercase.Value;
        if (request.PasswordRequireNumber.HasValue) settings.PasswordRequireNumber = request.PasswordRequireNumber.Value;
        if (request.PasswordRequireSpecial.HasValue) settings.PasswordRequireSpecial = request.PasswordRequireSpecial.Value;
        if (request.PasswordExpiryDays.HasValue) settings.PasswordExpiryDays = request.PasswordExpiryDays.Value;
        if (request.LoginLockoutThreshold.HasValue) settings.LoginLockoutThreshold = request.LoginLockoutThreshold.Value;
        if (request.LoginLockoutMinutes.HasValue) settings.LoginLockoutMinutes = request.LoginLockoutMinutes.Value;
        if (request.Require2FA.HasValue) settings.Require2FA = request.Require2FA.Value;
        if (request.AuditRetentionDays.HasValue) settings.AuditRetentionDays = request.AuditRetentionDays.Value;
        if (request.AuditEnabled.HasValue) settings.AuditEnabled = request.AuditEnabled.Value;
        if (request.LogoUrl != null) settings.LogoUrl = request.LogoUrl;
        if (request.PrimaryColor != null) settings.PrimaryColor = request.PrimaryColor;
        if (request.CompanyName != null) settings.CompanyName = request.CompanyName;

        tenant.Settings = settings;
        _tenantRepository.Update(tenant);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

/// <summary>
/// Handler for GetAvailablePermissionsForTenantCreationQuery
/// Returns permissions that can be assigned when creating a child tenant
/// </summary>
public sealed class GetAvailablePermissionsForTenantCreationQueryHandler
    : IQueryHandler<GetAvailablePermissionsForTenantCreationQuery, List<PermissionResponse>>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;

    public GetAvailablePermissionsForTenantCreationQueryHandler(
        IPermissionRepository permissionRepository,
        ITenantPermissionRepository tenantPermissionRepository,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IMapper mapper)
    {
        _permissionRepository = permissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    public async Task<Result<List<PermissionResponse>>> Handle(
        GetAvailablePermissionsForTenantCreationQuery request,
        CancellationToken ct)
    {
        // Get all permissions
        var allPermissions = await _permissionRepository.GetAllAsync(ct);
        
        List<Identity.Domain.Entities.Permission> availablePermissions;

        // Determine available permissions based on context
        if (!string.IsNullOrEmpty(request.ParentTenantId))
        {
            // Creating child of specific parent - use parent's permissions
            var parentId = _idEncryption.Decrypt(request.ParentTenantId);
            var parent = await _tenantRepository.GetByIdAsync(parentId, ct);
            if (parent == null)
            {
                return Error.NotFound("Parent tenant not found");
            }

            // Get parent's available permission IDs
            var parentPermissionIds = await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(parentId, ct);
            var parentPermissionSet = parentPermissionIds.ToHashSet();
            
            availablePermissions = allPermissions
                .Where(p => parentPermissionSet.Contains(p.Id))
                .ToList();
        }
        else if (_currentUser.TenantId.HasValue)
        {
            // Tenant admin creating root child - use their tenant's permissions
            var currentTenantPermissionIds = await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(_currentUser.TenantId.Value, ct);
            var tenantPermissionSet = currentTenantPermissionIds.ToHashSet();
            
            availablePermissions = allPermissions
                .Where(p => tenantPermissionSet.Contains(p.Id))
                .ToList();
        }
        else
        {
            // System admin creating root tenant - all permissions available
            availablePermissions = allPermissions.ToList();
        }

        // Map to response with encrypted IDs
        var result = availablePermissions
            .Select(p => _mapper.Map<PermissionResponse>(p))
            .OrderBy(p => p.Resource)
            .ThenBy(p => p.Action)
            .ToList();

        return result;
    }
}

/// <summary>
/// Handler for GetTenantPermissionsQuery - get permissions available to a specific tenant
/// Used by RolePermissionsDialog when assigning permissions to roles
/// </summary>
public class GetTenantPermissionsQueryHandler(
    ITenantRepository tenantRepository,
    ITenantPermissionRepository tenantPermissionRepository,
    IPermissionRepository permissionRepository,
    IIdEncryptionService idEncryption,
    IDataScopeService dataScopeService,
    IMapper mapper
) : IQueryHandler<GetTenantPermissionsQuery, List<PermissionResponse>>
{
    private readonly ITenantRepository _tenantRepository = tenantRepository;
    private readonly ITenantPermissionRepository _tenantPermissionRepository = tenantPermissionRepository;
    private readonly IPermissionRepository _permissionRepository = permissionRepository;
    private readonly IIdEncryptionService _idEncryption = idEncryption;
    private readonly IDataScopeService _dataScopeService = dataScopeService;
    private readonly IMapper _mapper = mapper;

    public async Task<Result<List<PermissionResponse>>> Handle(
        GetTenantPermissionsQuery request,
        CancellationToken ct)
    {
        // Decrypt tenant ID
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        
        // Verify tenant exists
        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
        if (tenant == null)
        {
            return Error.NotFound("Tenant not found");
        }

        // Check data scope access
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.view", ct);
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId))
        {
            return Error.NotFound("Tenant not found");
        }

        // Get permissions assigned to this tenant
        var permissionIds = await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(tenantId, ct);
        var permissionIdSet = permissionIds.ToHashSet();
        
        // Get all permissions and filter to this tenant's
        var allPermissions = await _permissionRepository.GetAllAsync(ct);
        var tenantPermissions = allPermissions
            .Where(p => permissionIdSet.Contains(p.Id))
            .ToList();

        // Map to response
        var result = tenantPermissions
            .Select(p => _mapper.Map<PermissionResponse>(p))
            .OrderBy(p => p.Resource)
            .ThenBy(p => p.Action)
            .ToList();

        return result;
    }
}

