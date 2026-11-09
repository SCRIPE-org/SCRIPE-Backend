using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Events;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handler for UpdateTenantPermissionsCommand
/// Implements permission inheritance rules - cannot assign permissions parent doesn't have
/// </summary>
public sealed class UpdateTenantPermissionsCommandHandler
    : IRequestHandler<UpdateTenantPermissionsCommand, Result>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly IRolePermissionRepository _rolePermissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditService _auditService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;

    public UpdateTenantPermissionsCommandHandler(
        ITenantRepository tenantRepository,
        IPermissionRepository permissionRepository,
        ITenantPermissionRepository tenantPermissionRepository,
        IRolePermissionRepository rolePermissionRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        IAuditService auditService,
        IAdminPermissionCache permissionCache,
        IPublisher publisher,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _permissionRepository = permissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _rolePermissionRepository = rolePermissionRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _auditService = auditService;
        _permissionCache = permissionCache;
        _publisher = publisher;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateTenantPermissionsCommand request, CancellationToken ct)
    {
        // Decrypt tenant ID
        var tenantIdDecrypted = _idEncryption.TryDecrypt(request.TenantId);
        if (tenantIdDecrypted is null)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
            );
        }
        var tenantId = tenantIdDecrypted.Value;

        if (
            !_currentUser.HasPermission("tenants.update") || !_currentUser.CanAccessTenant(tenantId)
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["entity.accessDenied", new { entity = _l.Entity("tenant") }]
            );
        }

        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
        if (tenant == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Validate Data Scope - can user modify this tenant?
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.update",
            ct
        );
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId))
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["entity.accessDenied", new { entity = _l.Entity("tenant") }]
            );
        }

        // Decrypt and validate requested permission IDs.
        // Preserve caller order while collapsing duplicates to avoid duplicate junction inserts.
        var requestedPermissionIds = new List<Guid>();
        var seenPermissionIds = new HashSet<Guid>();
        foreach (var encryptedId in request.PermissionIds ?? new List<string>())
        {
            // A malformed entry is excluded from the requested set rather than
            // crashing the whole request -- it can only narrow what gets
            // assigned, never assign something unintended.
            var permIdDecrypted = _idEncryption.TryDecrypt(encryptedId);
            if (permIdDecrypted is null)
                continue;
            if (seenPermissionIds.Add(permIdDecrypted.Value))
            {
                requestedPermissionIds.Add(permIdDecrypted.Value);
            }
        }

        var requestedPermissions = await _permissionRepository.GetByIdsAsync(
            requestedPermissionIds,
            ct
        );
        var permissionLookup = requestedPermissions.ToDictionary(p => p.Id, p => p);
        if (permissionLookup.Count != requestedPermissionIds.Count)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("permission"));
        }

        // Validate permission inheritance:
        // - System admins (TenantId = null) can assign any permission
        // - Tenant admins can only assign permissions they have
        if (_currentUser.TenantId != null)
        {
            var currentUserPermissionCodes = _currentUser.Permissions.ToHashSet(
                StringComparer.OrdinalIgnoreCase
            );
            foreach (var permId in requestedPermissionIds)
            {
                var permission = permissionLookup[permId];
                if (!currentUserPermissionCodes.Contains(permission.PermissionCode))
                {
                    return Error.Forbidden(
                        ErrorCodes.PermissionEscalation,
                        _l[
                            "role.permissionEscalation",
                            new { permission = permission.PermissionCode }
                        ]
                    );
                }
            }
        }

        // Get existing ACTIVE tenant permissions (for diff calculation)
        var existingTenantPermissions = await _tenantPermissionRepository.GetByTenantIdAsync(
            tenantId,
            ct
        );
        var existingPermissionIds = existingTenantPermissions
            .Select(tp => tp.PermissionId)
            .ToHashSet();

        // Calculate diff for audit log and cascade
        var addedCount = requestedPermissionIds.Except(existingPermissionIds).Count();
        var removedPermissionIds = existingPermissionIds.Except(requestedPermissionIds).ToList();

        // ── CASCADE: Remove revoked permissions from roles + descendant tenants (BFS) ──
        var cascadedFromRoles = 0;
        var cascadedFromDescendants = 0;
        if (removedPermissionIds.Count > 0)
        {
            // 1. Remove from THIS tenant's roles (unlock → delete → relock inside)
            cascadedFromRoles =
                await _rolePermissionRepository.HardDeletePermissionsFromTenantRolesAsync(
                    new[] { tenantId },
                    removedPermissionIds,
                    ct
                );

            // 2. BFS: cascade level-by-level through child tenants
            var currentLevelParentIds = new List<Guid> { tenantId };
            while (true)
            {
                // Get direct children of current level parents
                var childIds = await _tenantRepository.GetDirectChildIdsAsync(
                    currentLevelParentIds,
                    ct
                );
                if (childIds.Count == 0)
                    break;

                // Filter: which children actually have any of the removed perms?
                var affectedIds =
                    await _tenantPermissionRepository.FilterTenantIdsHavingAnyPermissionsAsync(
                        childIds,
                        removedPermissionIds,
                        ct
                    );
                if (affectedIds.Count == 0)
                    break; // EARLY TERMINATION

                // Remove from affected children's roles (unlock → delete → relock)
                cascadedFromRoles +=
                    await _rolePermissionRepository.HardDeletePermissionsFromTenantRolesAsync(
                        affectedIds,
                        removedPermissionIds,
                        ct
                    );

                // Remove from affected children's tenant permissions
                cascadedFromDescendants +=
                    await _tenantPermissionRepository.HardDeletePermissionsFromTenantsAsync(
                        affectedIds,
                        removedPermissionIds,
                        ct
                    );

                // Next level: only go deeper from affected tenants
                currentLevelParentIds = affectedIds.ToList();
            }
        }

        // NUKE AND RE-INSERT pattern:
        // Hard-delete ALL existing tenant permissions (including soft-deleted ghosts)
        // to avoid unique constraint violations, then insert the desired set fresh.
        await _tenantPermissionRepository.RemoveAllDirectAsync(tenantId, ct);

        // Insert all requested permissions as fresh records
        if (requestedPermissionIds.Count > 0)
        {
            var assignedAt = DateTime.UtcNow;
            var newTenantPermissions = requestedPermissionIds
                .Select(permId => new TenantPermission
                {
                    TenantId = tenantId,
                    PermissionId = permId,
                    AssignedBy = _currentUser.Id ?? Guid.Empty,
                    AssignedAt = assignedAt,
                })
                .ToList();

            await _tenantPermissionRepository.AddRangeAsync(newTenantPermissions, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.TenantPermissionsUpdated,
            System.Text.Json.JsonSerializer.Serialize(
                new
                {
                    TenantId = tenantId,
                    TenantName = tenant.Name,
                    Added = addedCount,
                    Removed = removedPermissionIds.Count,
                    CascadedRolePermissionsRemoved = cascadedFromRoles,
                    CascadedDescendantPermissionsRemoved = cascadedFromDescendants,
                }
            ),
            ct
        );

        // Invalidate all admin permission caches — tenant permission changes
        // affect what permissions are available to all admins in this tenant
        _permissionCache.InvalidateAll();

        // Publish domain event for cross-module integration
        IReadOnlyList<Permission> removedPermissions =
            removedPermissionIds.Count == 0
                ? Array.Empty<Permission>()
                : await _permissionRepository.GetByIdsAsync(removedPermissionIds, ct);
        var eventPermissionLookup = requestedPermissions
            .Concat(removedPermissions)
            .GroupBy(p => p.Id)
            .ToDictionary(g => g.Key, g => g.First());

        var addedCodes = requestedPermissionIds
            .Except(existingPermissionIds)
            .Select(id =>
                eventPermissionLookup.TryGetValue(id, out var p) ? p.PermissionCode : null
            )
            .Where(c => c != null)
            .Select(c => c!)
            .ToList();
        var removedCodes = removedPermissionIds
            .Select(id =>
                eventPermissionLookup.TryGetValue(id, out var p) ? p.PermissionCode : null
            )
            .Where(c => c != null)
            .Select(c => c!)
            .ToList();

        await _publisher.Publish(
            new DomainEventNotification<TenantPermissionsChangedEvent>(
                new TenantPermissionsChangedEvent(
                    TenantId: tenantId,
                    AddedPermissions: addedCodes,
                    RemovedPermissions: removedCodes,
                    ChangedByAdminId: _currentUser.Id ?? Guid.Empty
                )
            ),
            ct
        );

        return Result.Success();
    }
}
