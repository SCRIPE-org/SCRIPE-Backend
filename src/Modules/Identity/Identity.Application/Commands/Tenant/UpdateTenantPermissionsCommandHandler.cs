using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handler for UpdateTenantPermissionsCommand.
/// Implements permission inheritance rules — cannot assign permissions parent doesn't have.
/// </summary>
public sealed partial class UpdateTenantPermissionsCommandHandler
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
    private readonly ITenantGuardianService? _guardianService;
    private readonly IRlsElevationScope? _rlsElevation;
    private readonly ICacheService? _cacheService;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateTenantPermissionsCommandHandler"/>.
    /// </summary>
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
        ILocalizer localizer,
        ITenantGuardianService? guardianService = null,
        IRlsElevationScope? rlsElevation = null,
        ICacheService? cacheService = null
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
        _guardianService = guardianService;
        _rlsElevation = rlsElevation;
        _cacheService = cacheService;
    }

    /// <summary>
    /// Updates granted permissions for a tenant and cascades revocations to roles and descendant tenants.
    /// </summary>
    public async Task<Result> Handle(UpdateTenantPermissionsCommand request, CancellationToken ct)
    {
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

        if (
            request.RowVersion is { Length: > 0 }
            && tenant.RowVersion is { Length: > 0 }
            && !tenant.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The tenant record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        if (tenant.IsInternal)
        {
            if (_guardianService is not null)
            {
                var guardResult = await _guardianService.ValidateTenantPermissionMutation(
                    tenant.Id,
                    ct
                );
                if (guardResult.IsFailure)
                    return guardResult;
            }

            return Error.Forbidden(ErrorCodes.Forbidden, _l["tenant.internalPermissionsProtected"]);
        }

        // Preserve caller order while collapsing duplicates; fail closed on any malformed/blank permission ID.
        if (
            !EncryptedIdListResolver.TryResolveAll(
                request.PermissionIds ?? [],
                _idEncryption,
                out var requestedPermissionIds
            )
        )
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("permission") }]
            );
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

        // Permission inheritance: tenant admins can only assign permissions they hold.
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

        return await ApplyAndCascadePermissionChangesAsync(
            tenant,
            tenantId,
            requestedPermissionIds,
            requestedPermissions,
            ct
        );
    }
}
