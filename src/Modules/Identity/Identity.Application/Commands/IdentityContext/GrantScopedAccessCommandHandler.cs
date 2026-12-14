using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Admin;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Represents the GrantScopedAccessCommandHandler type.
/// </summary>
public sealed partial class GrantScopedAccessCommandHandler
    : IRequestHandler<GrantScopedAccessCommand, Result<string>>
{
    private static readonly string[] ValidScopes =
    [
        "own",
        "own_tenant",
        "hierarchy",
        "all_tenants",
    ];

    private readonly IScopeGrantRepository _scopeGrants;
    private readonly IPermissionRepository _permissions;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly IAdminRepository? _adminRepository;
    private readonly IDataScopeService? _dataScopeService;
    private readonly IOperationalScopeCacheStampService? _scopeCacheStamp;

    /// <summary>
    /// Initializes a new instance of the <see cref="GrantScopedAccessCommandHandler"/> class.
    /// </summary>
    public GrantScopedAccessCommandHandler(
        IScopeGrantRepository scopeGrants,
        IPermissionRepository permissions,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IAdminPermissionCache permissionCache,
        IPublisher publisher,
        ILocalizer l,
        IAdminRepository? adminRepository = null,
        IDataScopeService? dataScopeService = null,
        IOperationalScopeCacheStampService? scopeCacheStamp = null
    )
    {
        _scopeGrants = scopeGrants;
        _permissions = permissions;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _permissionCache = permissionCache;
        _publisher = publisher;
        _l = l;
        _adminRepository = adminRepository;
        _dataScopeService = dataScopeService;
        _scopeCacheStamp = scopeCacheStamp;
    }

    /// <summary>
    /// Handles the grant scoped access operation.
    /// </summary>
    public async Task<Result<string>> Handle(GrantScopedAccessCommand request, CancellationToken ct)
    {
        if (!_currentUser.Id.HasValue)
        {
            return Error.Unauthorized();
        }

        if (!ValidScopes.Contains(request.Scope))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "Scope" }]
            );
        }

        var adminIdDecrypted = _idEncryption.TryDecrypt(request.AdminId);
        if (adminIdDecrypted is null || adminIdDecrypted == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        }
        var adminId = adminIdDecrypted.Value;
        var isProtected = AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser);

        if (!isProtected && adminId == _currentUser.Id.Value)
        {
            return AccountScopePolicyHelper.Forbidden(
                _l,
                ErrorCodes.Forbidden,
                "identityContext.cannotGrantToSelf"
            );
        }

        Guid? targetTenantId = _currentUser.TenantId;
        if (_adminRepository != null)
        {
            var targetAdmin = await _adminRepository.GetWithRolesAsync(adminId, ct);
            if (targetAdmin is null || targetAdmin.IsDeleted || !targetAdmin.IsActive)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }

            targetTenantId = targetAdmin.TenantId;

            if (!isProtected)
            {
                if (_dataScopeService != null)
                {
                    var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                        "identity_context.scopes_manage",
                        ct
                    );
                    if (!AdminMutationScopeGuard.CanMutateAccount(targetAdmin, accessibleTenantIds))
                    {
                        return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
                    }
                }
                else if (
                    !_currentUser.TenantId.HasValue
                    || targetAdmin.TenantId != _currentUser.TenantId
                )
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
                }
            }
        }

        var permission = await _permissions.GetByCodeAsync(
            request.PermissionResource,
            request.PermissionAction,
            ct
        );
        if (permission is null)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("permission") }]
            );
        }

        if (!isProtected)
        {
            if (
                string.Equals(
                    request.Scope,
                    DataScope.AllTenants,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return AccountScopePolicyHelper.Forbidden(_l);
            }

            if (permission.PlatformOnly && _currentUser.TenantId.HasValue)
            {
                return AccountScopePolicyHelper.Forbidden(
                    _l,
                    ErrorCodes.PermissionEscalation,
                    "auth.forbidden"
                );
            }

            var permissionCode = $"{permission.Resource}.{permission.Action}";
            if (!AccountScopePolicyHelper.HasPermission(_currentUser, permissionCode))
            {
                return AccountScopePolicyHelper.Forbidden(
                    _l,
                    ErrorCodes.PermissionEscalation,
                    "auth.forbidden"
                );
            }

            if (_dataScopeService != null && !_dataScopeService.CanAccessScope(request.Scope))
            {
                return AccountScopePolicyHelper.Forbidden(
                    _l,
                    ErrorCodes.PermissionEscalation,
                    "auth.forbidden"
                );
            }

            if (
                _currentUser.PermissionScopes.TryGetValue(permissionCode, out var callerScope)
                && AccountScopePolicyHelper.ScopeRank(request.Scope)
                    > AccountScopePolicyHelper.ScopeRank(callerScope)
            )
            {
                return AccountScopePolicyHelper.Forbidden(
                    _l,
                    ErrorCodes.PermissionEscalation,
                    "auth.forbidden"
                );
            }
        }

        var recordScopeResult = ResolveValidatedRecordScope(
            request.RecordScope,
            permission,
            isProtected
        );
        if (recordScopeResult.IsFailure)
        {
            return recordScopeResult.Error!;
        }

        string? normalizedRecordScope = recordScopeResult.Value;

        var grant = new ScopeGrant
        {
            AdminId = adminId,
            TenantId = targetTenantId,
            PermissionId = permission.Id,
            Scope = request.Scope,
            RecordScope = normalizedRecordScope,
            DelegationId = request.DelegationId,
            Reason = request.Reason,
            GrantedAt = DateTime.UtcNow,
            ExpiresAt = request.ExpiresAt,
            GrantedByAdminId = _currentUser.Id.Value,
        };

        await _scopeGrants.AddAsync(grant, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        _permissionCache.InvalidateAdmin(adminId);
        if (
            _scopeCacheStamp is not null
            && targetTenantId is Guid scopeTenantId
            && scopeTenantId != Guid.Empty
        )
        {
            await _scopeCacheStamp.BumpAsync(adminId, scopeTenantId, ct);
        }

        await _publisher.Publish(
            new DomainEventNotification<ScopedAccessGrantedEvent>(
                new ScopedAccessGrantedEvent(
                    AdminId: adminId,
                    PermissionId: permission.Id,
                    Scope: request.Scope,
                    GrantedByAdminId: _currentUser.Id.Value,
                    ExpiresAt: request.ExpiresAt
                )
            ),
            ct
        );

        return _idEncryption.Encrypt(grant.Id);
    }
}
