using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Handler for assign permissions command
/// </summary>
public sealed class AssignPermissionsToRoleCommandHandler
    : ICommandHandler<AssignPermissionsToRoleCommand, bool>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly IRolePermissionRepository _rolePermissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IRoleAuditService _roleAuditService;
    private readonly ITenantGuardianService _guardianService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ICacheService _cacheService;
    private readonly ILocalizer _l;

    public AssignPermissionsToRoleCommandHandler(
        IRoleRepository roleRepository,
        IPermissionRepository permissionRepository,
        IRolePermissionRepository rolePermissionRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IRoleAuditService roleAuditService,
        ITenantGuardianService guardianService,
        IAdminPermissionCache permissionCache,
        ICacheService cacheService,
        ILocalizer localizer
    )
    {
        _roleRepository = roleRepository;
        _permissionRepository = permissionRepository;
        _rolePermissionRepository = rolePermissionRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _roleAuditService = roleAuditService;
        _guardianService = guardianService;
        _permissionCache = permissionCache;
        _cacheService = cacheService;
        _l = localizer;
    }

    public async Task<Result<bool>> Handle(
        AssignPermissionsToRoleCommand request,
        CancellationToken ct
    )
    {
        var roleId = _idEncryption.TryDecrypt(request.RoleId);
        if (!roleId.HasValue)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
        }

        // 1. Get Role (Validation only)
        var role = await _roleRepository.GetByIdAsync(roleId.Value, ct);
        if (role == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
        }

        // Guardian validation: block permission changes on locked roles
        var guardianResult = await _guardianService.ValidateRolePermissionChange(roleId.Value, ct);
        if (guardianResult.IsFailure)
        {
            return Result.Failure<bool>(guardianResult.Error);
        }

        // 2. Parse and validate new assignments
        var userPermissionCodes = _currentUser.Permissions.ToHashSet(
            StringComparer.OrdinalIgnoreCase
        );

        var validAssignments =
            new List<(Guid PermissionId, string? Scope, List<string>? Restrictions)>();
        foreach (var assignment in request.Permissions)
        {
            var permissionId = _idEncryption.TryDecrypt(assignment.PermissionId);
            if (!permissionId.HasValue)
                continue;

            // Verify permission exists and user has it
            var permission = await _permissionRepository.GetByIdAsync(permissionId.Value, ct);
            if (permission == null)
                continue;

            var permissionCode = $"{permission.Resource}.{permission.Action}";
            if (!userPermissionCodes.Contains(permissionCode))
            {
                return Error.Forbidden(
                    ErrorCodes.PermissionEscalation,
                    _l["role.permissionEscalation", new { permission = permissionCode }]
                );
            }

            validAssignments.Add(
                (
                    permissionId.Value,
                    assignment.ScopeOverride,
                    assignment.RestrictedFields?.ToList()
                )
            );
        }

        // 3. Fetch existing permissions for Audit (AsNoTracking - purely for diffing)
        var oldPermissionIds = (await _rolePermissionRepository.GetByRoleIdAsync(role.Id, ct))
            .Select(rp => rp.PermissionId)
            .ToList();

        // 4. "Nuke and Pave" Strategy using Direct DB Operations
        // This avoids Concurrency/GlobalFilter issues entirely.

        // Step 4a: Hard Delete ALL permissions for this role (ignoring filters)
        await _roleRepository.RemoveAllPermissionsDirectAsync(role.Id, ct);

        // Step 4b: Prepare new RolePermission entities
        var newRolePermissions = new List<RolePermission>();
        foreach (var (permId, scope, restrictions) in validAssignments)
        {
            newRolePermissions.Add(
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = role.Id,
                    PermissionId = permId,
                    ScopeOverride = scope,
                    RestrictedFieldsJson =
                        restrictions != null
                            ? System.Text.Json.JsonSerializer.Serialize(restrictions)
                            : null,
                }
            );
        }

        // Step 4c: Bulk Insert directly to DbSet
        if (newRolePermissions.Count > 0)
        {
            await _roleRepository.AddPermissionsDirectAsync(newRolePermissions, ct);
        }

        // We don't need _unitOfWork.SaveChangesAsync() here because AddPermissionsDirectAsync does it internally.
        // However, if we were in a transaction, we'd commit here. The repo method calls SaveChangesAsync.

        // Audit log
        var newActiveIds = validAssignments.Select(x => x.PermissionId).ToList();
        var addedPermissions = newActiveIds.Except(oldPermissionIds).ToList();
        var removedPermissions = oldPermissionIds.Except(newActiveIds).ToList();

        if (addedPermissions.Count > 0 || removedPermissions.Count > 0)
        {
            await _roleAuditService.LogPermissionsChangeAsync(
                new RolePermissionsAuditEvent(
                    RoleId: roleId.Value,
                    AddedPermissionIds: addedPermissions,
                    RemovedPermissionIds: removedPermissions,
                    ModifiedBy: _currentUser.Id,
                    OccurredAt: DateTime.UtcNow
                ),
                ct
            );
        }

        // Invalidate permission cache for all admins with this role
        // They'll get fresh permissions on their next request
        _permissionCache.InvalidateByRole(roleId.Value);

        // Explicitly invalidate query cache for role detail / permissions
        // This ensures the next GET request returns fresh data
        await _cacheService.RemoveByPrefixAsync("Roles:");
        await _cacheService.RemoveByPrefixAsync("Permissions:");

        return true;
    }
}
