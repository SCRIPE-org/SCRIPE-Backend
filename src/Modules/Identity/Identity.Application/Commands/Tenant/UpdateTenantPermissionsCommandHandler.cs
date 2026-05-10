using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Events;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handler for UpdateTenantPermissionsCommand
/// Implements permission inheritance rules - cannot assign permissions parent doesn't have
/// </summary>
public sealed class UpdateTenantPermissionsCommandHandler
    : ICommandHandler<UpdateTenantPermissionsCommand>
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
        var tenantId = _idEncryption.Decrypt(request.TenantId);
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

        // Get all permissions for lookup
        var allPermissions = await _permissionRepository.GetAllAsync(ct);
        var permissionLookup = allPermissions.ToDictionary(p => p.Id, p => p);

        // Decrypt and validate requested permission IDs
        var requestedPermissionIds = new List<Guid>();
        foreach (var encryptedId in request.PermissionIds ?? new List<string>())
        {
            var permId = _idEncryption.Decrypt(encryptedId);
            if (!permissionLookup.ContainsKey(permId))
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("permission"));
            }
            requestedPermissionIds.Add(permId);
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
        foreach (var permId in requestedPermissionIds)
        {
            var newTenantPerm = new Identity.Domain.Entities.TenantPermission
            {
                TenantId = tenantId,
                PermissionId = permId,
                AssignedBy = _currentUser.Id ?? Guid.Empty,
                AssignedAt = DateTime.UtcNow,
            };
            await _tenantPermissionRepository.AddAsync(newTenantPerm, ct);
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
        var addedCodes = requestedPermissionIds
            .Except(existingPermissionIds)
            .Select(id => permissionLookup.TryGetValue(id, out var p) ? p.PermissionCode : null)
            .Where(c => c != null)
            .Select(c => c!)
            .ToList();
        var removedCodes = removedPermissionIds
            .Select(id => permissionLookup.TryGetValue(id, out var p) ? p.PermissionCode : null)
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
