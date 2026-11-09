using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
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
    : IRequestHandler<AssignPermissionsToRoleCommand, Result<bool>>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly IRolePermissionRepository _rolePermissionRepository;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IRoleAuditService _roleAuditService;
    private readonly ITenantGuardianService _guardianService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ICacheService _cacheService;
    private readonly ILocalizer _l;
    private readonly ICustomFieldRequiredFieldsQuery _requiredFields;

    public AssignPermissionsToRoleCommandHandler(
        IRoleRepository roleRepository,
        IPermissionRepository permissionRepository,
        IRolePermissionRepository rolePermissionRepository,
        ITenantPermissionRepository tenantPermissionRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IRoleAuditService roleAuditService,
        ITenantGuardianService guardianService,
        IAdminPermissionCache permissionCache,
        ICacheService cacheService,
        ILocalizer localizer,
        ICustomFieldRequiredFieldsQuery requiredFields
    )
    {
        _roleRepository = roleRepository;
        _permissionRepository = permissionRepository;
        _rolePermissionRepository = rolePermissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _roleAuditService = roleAuditService;
        _guardianService = guardianService;
        _permissionCache = permissionCache;
        _cacheService = cacheService;
        _l = localizer;
        _requiredFields = requiredFields;
    }

    public async Task<Result<bool>> Handle(
        AssignPermissionsToRoleCommand request,
        CancellationToken ct
    )
    {
        Guid? roleId = Guid.TryParse(request.RoleId, out var directRoleId)
            ? directRoleId
            : _idEncryption.TryDecrypt(request.RoleId);

        if (!roleId.HasValue)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
        }

        // 1. Get Role (Validation only) - tries scoped lookup first, falls back to ignoring filters for cross-tenant platform admin operations
        var role =
            await _roleRepository.GetByIdAsync(roleId.Value, ct)
            ?? await _roleRepository.GetByIdIgnoringFiltersAsync(roleId.Value, ct);
        if (role == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
        }

        if (!_currentUser.HasPermissionForTenant("roles.manage_permissions", role.TenantId))
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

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

        var requestedAssignments =
            new List<(Guid PermissionId, string? Scope, List<string>? Restrictions)>();
        var seenPermissionIds = new HashSet<Guid>();

        foreach (var assignment in request.Permissions)
        {
            var permissionId = Guid.TryParse(assignment.PermissionId, out var directPermId)
                ? directPermId
                : _idEncryption.TryDecrypt(assignment.PermissionId);

            if (!permissionId.HasValue)
                continue;

            if (!seenPermissionIds.Add(permissionId.Value))
                continue;

            requestedAssignments.Add(
                (
                    permissionId.Value,
                    assignment.ScopeOverride,
                    assignment.RestrictedFields?.ToList()
                )
            );
        }

        var permissionsById = (
            await _permissionRepository.GetByIdsAsync(seenPermissionIds, ct)
        ).ToDictionary(permission => permission.Id);

        HashSet<Guid>? tenantAllowedPermissionIds = null;
        if (role.TenantId.HasValue)
        {
            var tenantPermIds = await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(
                role.TenantId.Value,
                ct
            );
            tenantAllowedPermissionIds = tenantPermIds.ToHashSet();
        }

        var validAssignments =
            new List<(Guid PermissionId, string? Scope, List<string>? Restrictions)>();
        foreach (var (permissionId, scope, restrictions) in requestedAssignments)
        {
            if (!permissionsById.TryGetValue(permissionId, out var permission))
                continue;

            var permissionCode = $"{permission.Resource}.{permission.Action}";
            if (!userPermissionCodes.Contains(permissionCode))
            {
                return Error.Forbidden(
                    ErrorCodes.PermissionEscalation,
                    _l["role.permissionEscalation", new { permission = permissionCode }]
                );
            }

            // PlatformOnly permissions are NEVER grantable to a tenant-scoped role --
            // same invariant TenantPermissionManager already enforces on its own two
            // grant paths (module/feature sync, bundle sync). This manual assignment
            // endpoint is a third path into RolePermission and didn't re-apply it.
            if (permission.PlatformOnly && role.TenantId.HasValue)
            {
                return Error.Forbidden(
                    ErrorCodes.PermissionEscalation,
                    _l[
                        "role.platformOnlyPermissionOnTenantRole",
                        new { permission = permissionCode }
                    ]
                );
            }

            // A tenant role cannot be assigned a capability that the tenant does not possess
            if (
                role.TenantId.HasValue
                && tenantAllowedPermissionIds != null
                && !tenantAllowedPermissionIds.Contains(permissionId)
            )
            {
                return Error.Forbidden(
                    ErrorCodes.PermissionEscalation,
                    _l["role.tenantLacksPermission", new { permission = permissionCode }]
                );
            }

            validAssignments.Add((permissionId, scope, restrictions));
        }

        // Tier 1 field-level security, ruling R6, the ROLE-RESTRICTION half of the guard.
        // A currently-required custom field may not be added to a restriction list: a
        // save can never omit it, so a caller restricted from supplying it would be
        // holding a role that makes every record of that entity type unsavable to them.
        // Checked here, before step 4's nuke-and-pave, so a rejection leaves the role's
        // existing permissions untouched -- consistent with every other validation gate
        // above running before any mutation. Grouped by resource so a role naming the
        // same resource on more than one permission (e.g. both .view and .update) costs
        // one lookup, not one per assignment.
        var resourcesWithRestrictions = validAssignments
            .Where(a => a.Restrictions is { Count: > 0 })
            .Select(a => permissionsById[a.PermissionId].Resource)
            .Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var resource in resourcesWithRestrictions)
        {
            // Never null by contract (see ICustomFieldRequiredFieldsQuery), but
            // defended anyway: a bug in an implementation must not turn into an
            // unhandled NullReferenceException on a request that would otherwise
            // succeed cleanly.
            var requiredKeys =
                await _requiredFields.GetRequiredFieldKeysAsync(resource, ct)
                ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (permissionId, _, restrictions) in validAssignments)
            {
                if (restrictions is not { Count: > 0 })
                {
                    continue;
                }
                if (
                    !string.Equals(
                        permissionsById[permissionId].Resource,
                        resource,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    continue;
                }

                var conflicting = restrictions.Where(requiredKeys.Contains).ToList();
                if (conflicting.Count > 0)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        _l[
                            "fieldRestriction.requiredFieldCannotBeRestricted",
                            new { field = string.Join(", ", conflicting) }
                        ]
                    );
                }
            }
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
