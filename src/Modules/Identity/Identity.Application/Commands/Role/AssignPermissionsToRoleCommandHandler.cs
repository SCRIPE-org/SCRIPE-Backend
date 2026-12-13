using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Handler for assign permissions command
/// </summary>
public sealed partial class AssignPermissionsToRoleCommandHandler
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
    private readonly IAdminRepository? _adminRepository;
    private readonly LandingTargetValidator? _landingTargetValidator;
    private readonly ILogger<AssignPermissionsToRoleCommandHandler>? _logger;
    private readonly IAuditService? _auditService;
    private readonly IRoleWorkspaceEntryPolicyRepository? _roleWorkspaceEntryPolicyRepository;
    private readonly INavigationCacheStampService? _navCacheStampService;

    /// <summary>
    /// Initializes a new instance of the <see cref="AssignPermissionsToRoleCommandHandler"/> class.
    /// </summary>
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
        ICustomFieldRequiredFieldsQuery requiredFields,
        IAdminRepository? adminRepository = null,
        LandingTargetValidator? landingTargetValidator = null,
        ILogger<AssignPermissionsToRoleCommandHandler>? logger = null,
        IAuditService? auditService = null,
        IRoleWorkspaceEntryPolicyRepository? roleWorkspaceEntryPolicyRepository = null,
        INavigationCacheStampService? navCacheStampService = null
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
        _adminRepository = adminRepository;
        _landingTargetValidator = landingTargetValidator;
        _logger = logger;
        _auditService = auditService;
        _roleWorkspaceEntryPolicyRepository = roleWorkspaceEntryPolicyRepository;
        _navCacheStampService = navCacheStampService;
    }

    /// <summary>
    /// Validates role permission assignments against privilege and field-restriction guards and replaces role permissions.
    /// </summary>
    public async Task<Result<bool>> Handle(
        AssignPermissionsToRoleCommand request,
        CancellationToken ct
    )
    {
        Guid? roleId = _idEncryption.TryDecrypt(request.RoleId);

        if (!roleId.HasValue || roleId.Value == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
        }

        // 1. Get Role (Validation only) - tries scoped lookup first, falls back to ignoring filters for cross-tenant platform admin operations
        var role = await _roleRepository.GetByIdAsync(roleId.Value, ct)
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

        if (!_currentUser.IsSystemProtectedAdmin)
        {
            var callerBestPriority = await RolePriorityPolicyHelper.ResolveCallerMinPriorityAsync(
                _currentUser,
                _adminRepository,
                _roleRepository,
                ct
            );
            if (callerBestPriority.HasValue && role.Priority <= callerBestPriority.Value)
            {
                return Error.Forbidden(
                    ErrorCodes.RoleInsufficientPriority,
                    _l[
                        "role.insufficientPriority",
                        new { priority = role.Priority, minPriority = callerBestPriority.Value }
                    ]
                );
            }
        }

        var validationResult = await ParseAndValidateAssignmentsAsync(role, request, ct);
        if (validationResult.IsFailure)
            return validationResult.Error;

        var (validAssignments, newPermissionCodes) = validationResult.Value;

        // Detect and flag stale role landing target policies when permission stripping removes
        // a view permission required by the role's configured DefaultLandingTarget.
        // Pass newPermissionCodes (empty HashSet when 0 permissions, never null) so PBAC is enforced strictly.
        if (
            !role.IsSystem
            && !string.IsNullOrWhiteSpace(role.DefaultLandingTarget)
            && _landingTargetValidator is not null
        )
        {
            var landingValidation = await _landingTargetValidator.ValidateForRoleAsync(
                role.DefaultLandingTarget,
                role.IsLandingEnforced,
                role.TenantId,
                rolePermissionCodes: newPermissionCodes,
                isSystemRole: role.IsSystem,
                ct
            );

            if (landingValidation.IsFailure)
            {
                _logger?.LogWarning(
                    "Role {RoleId} ({RoleCode}) has stale landing target '{DefaultLandingTarget}' (Enforced={IsLandingEnforced}) after permission assignment update: {Reason}",
                    role.Id,
                    role.Code,
                    role.DefaultLandingTarget,
                    role.IsLandingEnforced,
                    landingValidation.Error.Message
                );

                if (_auditService is not null)
                {
                    await _auditService.LogSecurityEventAsync(
                        "role.stale_landing_policy",
                        $"Role={role.Code};RoleId={role.Id};Target={role.DefaultLandingTarget};Enforced={role.IsLandingEnforced};Reason={landingValidation.Error.Code}",
                        ct
                    );
                }
            }
        }

        await AuditStaleWorkspaceEntryPoliciesAsync(role, newPermissionCodes, ct);

        // 3. Snapshot existing permissions BEFORE transactional deletion (AsNoTracking - for diffing & audit)
        var existingPermissions = await _rolePermissionRepository.GetByRoleIdAsync(role.Id, ct);
        var existingSnapshotByPermId = existingPermissions
            .Where(rp => !rp.IsDeleted && rp.IsActive)
            .GroupBy(rp => rp.PermissionId)
            .ToDictionary(
                g => g.Key,
                g =>
                    (
                        Scope: string.IsNullOrWhiteSpace(g.First().ScopeOverride)
                            ? null
                            : g.First().ScopeOverride!.Trim(),
                        RestrictionsJson: RolePermissionAssignmentValidator.NormalizeSerializedRestrictions(
                            g.First().RestrictedFieldsJson
                        ),
                        RecordScope: string.IsNullOrWhiteSpace(g.First().RecordScope)
                            ? null
                            : g.First().RecordScope!.Trim()
                    )
            );
        var oldPermissionIds = existingSnapshotByPermId.Keys.ToList();

        // 4. Transactional replacement ("Nuke and Pave") — failure rolls back cleanly on DB
        var newRolePermissions = RolePermissionAssignmentValidator.BuildRolePermissionEntities(
            role.Id,
            validAssignments
        );

        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result<bool>>(
            async cancellationToken =>
            {
                await _roleRepository.RemoveAllPermissionsDirectAsync(role.Id, cancellationToken);
                if (newRolePermissions.Count > 0)
                {
                    await _roleRepository.AddPermissionsDirectAsync(
                        newRolePermissions,
                        cancellationToken
                    );
                }

                return true;
            },
            ct
        );
        if (txResult.IsFailure)
            return txResult;

        // Audit log (additions, removals, AND scope/FLS modifications on retained permissions)
        var newActiveIds = validAssignments.Select(x => x.PermissionId).ToList();
        var addedPermissions = newActiveIds.Except(oldPermissionIds).ToList();
        var removedPermissions = oldPermissionIds.Except(newActiveIds).ToList();
        var modifiedPermissions = RolePermissionAssignmentValidator.FindModifiedPermissionIds(
            existingSnapshotByPermId,
            newRolePermissions
        );

        if (
            addedPermissions.Count > 0
            || removedPermissions.Count > 0
            || modifiedPermissions.Count > 0
        )
        {
            await _roleAuditService.LogPermissionsChangeAsync(
                new RolePermissionsAuditEvent(
                    RoleId: roleId.Value,
                    AddedPermissionIds: addedPermissions,
                    RemovedPermissionIds: removedPermissions,
                    ModifiedBy: _currentUser.Id,
                    OccurredAt: DateTime.UtcNow,
                    ModifiedPermissionIds: modifiedPermissions
                ),
                ct
            );

            if (modifiedPermissions.Count > 0 && _auditService is not null)
            {
                await _auditService.LogSecurityEventAsync(
                    "role.permissions_scope_or_fls_modified",
                    $"Role={role.Code};RoleId={role.Id};ModifiedPermissions={modifiedPermissions.Count}",
                    ct
                );
            }
        }

        // Invalidate permission cache for all admins with this role
        // They'll get fresh permissions on their next request
        _permissionCache.InvalidateByRole(roleId.Value);

        await BumpRoleNavigationCacheAfterPermissionChangeAsync(role.TenantId, ct);

        // Explicitly invalidate query cache for role detail / permissions
        // This ensures the next GET request returns fresh data
        var rolesPrefix = TenantCacheScope.BuildScopedPrefix(role.TenantId, "Roles:");
        var permissionsPrefix = TenantCacheScope.BuildScopedPrefix(role.TenantId, "Permissions:");
        await _cacheService.RemoveByPrefixAsync(rolesPrefix, ct);
        await _cacheService.RemoveByPrefixAsync(permissionsPrefix, ct);
        if (role.TenantId.HasValue)
        {
            // Platform-scoped admins (EffectiveTenantId == null) cache tenant role reads under unprefixed keys
            await _cacheService.RemoveByPrefixAsync("Roles:", ct);
            await _cacheService.RemoveByPrefixAsync("Permissions:", ct);
        }

        return true;
    }
}
