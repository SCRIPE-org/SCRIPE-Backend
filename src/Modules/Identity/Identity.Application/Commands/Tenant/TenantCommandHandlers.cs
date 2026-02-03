using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handler for CreateTenantCommand
/// Implements:
/// - Permission validation (creator can only assign permissions they have)
/// - Store TenantPermissions 
/// - Auto-create {CODE}_SUPER_ADMIN role with all selected permissions
/// - Auto-create {CODE}_DEFAULT role with 0 permissions
/// - Auto-create a super admin user with the SUPER_ADMIN role
/// </summary>
public sealed class CreateTenantCommandHandler : ICommandHandler<CreateTenantCommand, string>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;

    public CreateTenantCommandHandler(
        ITenantRepository tenantRepository,
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        IPermissionRepository permissionRepository,
        ITenantPermissionRepository tenantPermissionRepository,
        IIdEncryptionService idEncryption,
        IPasswordHasher passwordHasher,
        IUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser
    )
    {
        _tenantRepository = tenantRepository;
        _roleRepository = roleRepository;
        _adminRepository = adminRepository;
        _permissionRepository = permissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _idEncryption = idEncryption;
        _passwordHasher = passwordHasher;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(CreateTenantCommand request, CancellationToken ct)
    {
        // Check code uniqueness
        if (await _tenantRepository.CodeExistsAsync(request.Code, null, ct))
        {
            return Error.Conflict($"Tenant with code '{request.Code}' already exists");
        }

        var tenant = new Identity.Domain.Entities.Tenant
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Code = request.Code.ToUpperInvariant(),
            Description = request.Description,
            Address = request.Address,
            IsActive = true,
            HierarchyLevel = 0,
            HierarchyPath = "/",
        };

        // Handle parent tenant
        if (!string.IsNullOrEmpty(request.ParentTenantId))
        {
            var parentId = _idEncryption.Decrypt(request.ParentTenantId);
            var parent = await _tenantRepository.GetByIdAsync(parentId, ct);
            if (parent == null)
            {
                return Error.NotFound("Parent tenant not found");
            }

            // Validate Data Scope for Parent Tenant
            var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.create", ct);
            if (accessibleTenantIds != null)
            {
                if (!accessibleTenantIds.Contains(parent.Id))
                {
                    return Error.NotFound("Parent tenant not found");
                }
            }

            tenant.ParentTenantId = parentId;
            tenant.HierarchyLevel = parent.HierarchyLevel + 1;
            tenant.HierarchyPath = $"{parent.HierarchyPath}{parent.Id}/";
        }

        await _tenantRepository.AddAsync(tenant, ct);

        // === PERMISSION ASSIGNMENT ===
        var assignedPermissionIds = new List<Guid>();

        if (request.AvailablePermissionIds != null && request.AvailablePermissionIds.Count > 0)
        {
            // 🔒 SECURITY: Validate permissions are subset of creator's permissions
            var creatorPermissions = _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var allPermissions = await _permissionRepository.GetAllAsync(ct);
            var permissionLookup = allPermissions.ToDictionary(p => p.Id, p => p);
            var permissionCodeLookup = allPermissions.ToDictionary(p => p.PermissionCode, p => p, StringComparer.OrdinalIgnoreCase);

            foreach (var encryptedPermissionId in request.AvailablePermissionIds)
            {
                var permissionId = _idEncryption.Decrypt(encryptedPermissionId);
                if (!permissionLookup.TryGetValue(permissionId, out var permission))
                {
                    return Error.NotFound($"Permission not found: {encryptedPermissionId}");
                }

                // System SuperAdmin (TenantId = null) can assign any permission
                if (_currentUser.TenantId != null)
                {
                    if (!creatorPermissions.Contains(permission.PermissionCode))
                    {
                        return Error.Forbidden($"Cannot assign permission '{permission.PermissionCode}' that you don't have");
                    }
                }

                assignedPermissionIds.Add(permissionId);
            }

            // Store TenantPermissions
            var tenantPermissions = assignedPermissionIds.Select(pid => new TenantPermission
            {
                TenantId = tenant.Id,
                PermissionId = pid,
                AssignedBy = _currentUser.Id ?? Guid.Empty,
                AssignedAt = DateTime.UtcNow,
            });

            await _tenantPermissionRepository.AddRangeAsync(tenantPermissions, ct);
        }

        // === AUTO-CREATE ROLES ===
        
        // 1. Create {CODE}_SUPER_ADMIN role with ALL selected permissions
        var superAdminRole = new Identity.Domain.Entities.Role
        {
            Id = Guid.NewGuid(),
            Code = $"{tenant.Code}_SUPER_ADMIN",
            Name = $"{tenant.Name} Super Admin",
            NameEn = $"{tenant.Name} Super Admin",
            NameAr = $"مدير {tenant.Name} الأعلى",
            TenantId = tenant.Id,
            Priority = 1,
            IsSystem = true,
            IsDeletable = false,
            IsActive = true,
        };

        // Assign all selected permissions to SuperAdmin role
        foreach (var permissionId in assignedPermissionIds)
        {
            superAdminRole.RolePermissions.Add(new Identity.Domain.Entities.RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = superAdminRole.Id,
                PermissionId = permissionId,
            });
        }

        await _roleRepository.AddAsync(superAdminRole, ct);

        // 2. Create {CODE}_DEFAULT role with 0 permissions
        var defaultRole = new Identity.Domain.Entities.Role
        {
            Id = Guid.NewGuid(),
            Code = $"{tenant.Code}_DEFAULT",
            Name = $"{tenant.Name} Default",
            NameEn = $"{tenant.Name} Default",
            NameAr = $"الافتراضي لـ {tenant.Name}",
            TenantId = tenant.Id,
            Priority = 999,
            IsSystem = true,
            IsDeletable = false,
            IsActive = true,
        };

        await _roleRepository.AddAsync(defaultRole, ct);

        // === AUTO-CREATE SUPER ADMIN USER ===
        // Create a super admin user for the tenant with default credentials
        // Username: {tenant_code}_admin, Password: P@ssw0rd (should be changed on first login)
        var superAdminUsername = $"{tenant.Code.ToLowerInvariant()}_admin";
        const string defaultPassword = "P@ssw0rd"; // Default password - user should change on first login
        
        var superAdminUser = new Identity.Domain.Entities.Admin
        {
            Id = Guid.NewGuid(),
            Username = superAdminUsername,
            PasswordHash = _passwordHasher.Hash(defaultPassword),
            FirstName = "Super",
            LastName = "Admin",
            TenantId = tenant.Id,
            IsSuperAdmin = false, // Not a system super admin, just tenant super admin
            IsActive = true,
        };

        // Assign the SuperAdmin role to this user
        superAdminUser.AdminRoles.Add(new Identity.Domain.Entities.AdminRole
        {
            Id = Guid.NewGuid(),
            AdminId = superAdminUser.Id,
            RoleId = superAdminRole.Id,
            TenantId = tenant.Id,
            InheritToChildren = false,
            AssignedBy = _currentUser.Id,
        });

        await _adminRepository.AddAsync(superAdminUser, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(tenant.Id);
    }
}


/// <summary>
/// Handler for UpdateTenantCommand
/// </summary>
public sealed class UpdateTenantCommandHandler : ICommandHandler<UpdateTenantCommand>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;

    public UpdateTenantCommandHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        IDataScopeService dataScopeService
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result> Handle(UpdateTenantCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid tenant ID");
        }

        var tenant = await _tenantRepository.GetByIdAsync(id, ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound("Tenant not found");
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.update", ct);
        if (accessibleTenantIds != null)
        {
            if (!accessibleTenantIds.Contains(tenant.Id))
            {
                return Error.NotFound("Tenant not found");
            }
        }

        tenant.Name = request.Name;
        tenant.Description = request.Description;
        tenant.Address = request.Address;
        tenant.IsActive = request.IsActive;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

/// <summary>
/// Handler for DeleteTenantCommand
/// Supports cascade soft delete of entire tenant hierarchy
/// </summary>
public sealed class DeleteTenantCommandHandler : ICommandHandler<DeleteTenantCommand>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;

    public DeleteTenantCommandHandler(
        ITenantRepository tenantRepository,
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        IDataScopeService dataScopeService
    )
    {
        _tenantRepository = tenantRepository;
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result> Handle(DeleteTenantCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid tenant ID");
        }

        var tenant = await _tenantRepository.GetByIdAsync(id, ["ChildTenants"], ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound("Tenant not found");
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.delete", ct);
        if (accessibleTenantIds != null)
        {
            if (!accessibleTenantIds.Contains(tenant.Id))
            {
                return Error.NotFound("Tenant not found");
            }
        }

        // Check if tenant has children
        if (tenant.ChildTenants?.Count > 0)
        {
            if (!request.CascadeChildren)
            {
                var childCount = await _tenantRepository.GetDescendantCountAsync(tenant.Id, ct);
                return Error.Validation(
                    $"Cannot delete tenant with {childCount} descendant(s). Set CascadeChildren=true to delete the entire hierarchy."
                );
            }

            // CASCADE DELETE: Get all descendant tenant IDs using HierarchyPath
            var descendantIds = await _tenantRepository.GetDescendantIdsAsync(tenant.Id, ct);
            var allTenantIds = new List<Guid> { tenant.Id };
            allTenantIds.AddRange(descendantIds);

            // Soft delete all admins in these tenants
            await _adminRepository.BulkSoftDeleteByTenantIdsAsync(allTenantIds, ct);

            // Soft delete all roles in these tenants
            await _roleRepository.BulkSoftDeleteByTenantIdsAsync(allTenantIds, ct);

            // Soft delete all descendant tenants (bottom-up for integrity)
            foreach (var descendantId in descendantIds.Reverse())
            {
                var descendant = await _tenantRepository.GetByIdAsync(descendantId, ct);
                if (descendant != null && !descendant.IsDeleted)
                {
                    _tenantRepository.Delete(descendant);
                }
            }
        }

        // Finally delete the target tenant
        _tenantRepository.Delete(tenant);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
