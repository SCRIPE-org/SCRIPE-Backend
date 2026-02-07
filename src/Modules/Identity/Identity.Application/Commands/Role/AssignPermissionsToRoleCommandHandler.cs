using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Handler for assign permissions command
/// </summary>
public sealed class AssignPermissionsToRoleCommandHandler : ICommandHandler<AssignPermissionsToRoleCommand, bool>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly IRolePermissionRepository _rolePermissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IRoleAuditService _roleAuditService;

    public AssignPermissionsToRoleCommandHandler(
        IRoleRepository roleRepository,
        IPermissionRepository permissionRepository,
        IRolePermissionRepository rolePermissionRepository, // Injected
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IRoleAuditService roleAuditService)
    {
        _roleRepository = roleRepository;
        _permissionRepository = permissionRepository;
        _rolePermissionRepository = rolePermissionRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _roleAuditService = roleAuditService;
    }

    public async Task<Result<bool>> Handle(AssignPermissionsToRoleCommand request, CancellationToken ct)
    {
        var roleId = _idEncryption.TryDecrypt(request.RoleId);
        if (!roleId.HasValue)
        {
            return Error.NotFound("Role not found");
        }

        // 1. Get Role (Validation only)
        var role = await _roleRepository.GetByIdAsync(roleId.Value, ct);
        if (role == null)
        {
            return Error.NotFound("Role not found");
        }

        // 2. Parse and validate new assignments
        var userPermissionCodes = _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var validAssignments = new List<(Guid PermissionId, string? Scope, List<string>? Restrictions)>();
        foreach (var assignment in request.Permissions)
        {
            var permissionId = _idEncryption.TryDecrypt(assignment.PermissionId);
            if (!permissionId.HasValue) continue;

            // Verify permission exists and user has it
            var permission = await _permissionRepository.GetByIdAsync(permissionId.Value, ct);
            if (permission == null) continue;

            var permissionCode = $"{permission.Resource}.{permission.Action}";
            if (!userPermissionCodes.Contains(permissionCode))
            {
                return Error.Forbidden($"Cannot assign permission '{permissionCode}' that you do not have.");
            }

            validAssignments.Add((
                permissionId.Value, 
                assignment.ScopeOverride, 
                assignment.RestrictedFields?.ToList()
            ));
        }

        // 3. Fetch ALL existing permissions via Repository (Active + Soft Deleted)
        // We use the specific repository for link table management, decoupling from Role entity tracking.
        var allExistingPermissions = await _rolePermissionRepository.GetByRoleIdAsync(role.Id, ct);
        var existingMap = allExistingPermissions.ToDictionary(rp => rp.PermissionId);
        
        // Track for Audit
        var oldPermissionIds = allExistingPermissions
            .Where(rp => !rp.IsDeleted)
            .Select(rp => rp.PermissionId)
            .ToList();

        var processedPermissionIds = new HashSet<Guid>();

        // 4. Process Assignments (Resurrect/Update or Add)
        foreach (var (permId, scope, restrictions) in validAssignments)
        {
            if (existingMap.TryGetValue(permId, out var existingRp))
            {
                // UPDATE / RESURRECT
                existingRp.ScopeOverride = scope;
                existingRp.RestrictedFieldsJson = restrictions != null 
                    ? System.Text.Json.JsonSerializer.Serialize(restrictions) 
                    : null;
                
                // Resurrection Logic: Bring back from dead to avoid Unique Constraint violation
                if (existingRp.IsDeleted)
                {
                    existingRp.IsDeleted = false;
                    existingRp.DeletedAt = null;
                }
                existingRp.IsActive = true;
                
                // Note: EF Core tracks changes to 'existingRp' because it was loaded from context in the repo.
            }
            else
            {
                // ADD NEW
                var newRp = new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = role.Id,
                    PermissionId = permId,
                    ScopeOverride = scope,
                    RestrictedFieldsJson = restrictions != null 
                        ? System.Text.Json.JsonSerializer.Serialize(restrictions)
                        : null,
                    IsActive = true
                };
                
                await _rolePermissionRepository.AddAsync(newRp, ct);
            }
            
            processedPermissionIds.Add(permId);
        }

        // 5. Process Removals (via Repository)
        foreach (var rp in allExistingPermissions)
        {
            if (!processedPermissionIds.Contains(rp.PermissionId))
            {
                // Only delete if not already deleted (optimization)
                if (!rp.IsDeleted)
                {
                    await _rolePermissionRepository.DeleteAsync(rp, ct);
                }
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);

        // Audit log 
        var newActiveIds = validAssignments.Select(x => x.PermissionId).ToList();
        var addedPermissions = newActiveIds.Except(oldPermissionIds).ToList();
        var removedPermissions = oldPermissionIds.Except(newActiveIds).ToList();
        
        if (addedPermissions.Count > 0 || removedPermissions.Count > 0)
        {
            await _roleAuditService.LogPermissionsChangeAsync(new RolePermissionsAuditEvent(
                RoleId: roleId.Value,
                AddedPermissionIds: addedPermissions,
                RemovedPermissionIds: removedPermissions,
                ModifiedBy: _currentUser.Id,
                OccurredAt: DateTime.UtcNow
            ), ct);
        }

        return true;
    }
}

