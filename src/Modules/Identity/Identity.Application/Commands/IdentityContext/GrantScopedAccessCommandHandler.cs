using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.User;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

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
    private readonly IUserPermissionCache _permissionCache;
    private readonly IPublisher _publisher;
    private readonly ILocalizer _l;
    private readonly IUserRepository? _userRepository;
    private readonly IDataScopeService? _dataScopeService;
    private readonly IOperationalScopeCacheStampService? _scopeCacheStamp;
    private readonly ILogger<GrantScopedAccessCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="GrantScopedAccessCommandHandler"/> class.
    /// </summary>
    public GrantScopedAccessCommandHandler(
        IScopeGrantRepository scopeGrants,
        IPermissionRepository permissions,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IUserPermissionCache permissionCache,
        IPublisher publisher,
        ILocalizer l,
        IUserRepository? userRepository = null,
        IDataScopeService? dataScopeService = null,
        IOperationalScopeCacheStampService? scopeCacheStamp = null,
        ILogger<GrantScopedAccessCommandHandler>? logger = null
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
        _userRepository = userRepository;
        _dataScopeService = dataScopeService;
        _scopeCacheStamp = scopeCacheStamp;
        _logger = logger;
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

        var userIdDecrypted = _idEncryption.TryDecrypt(request.UserId);
        if (userIdDecrypted is null || userIdDecrypted == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("user") }]
            );
        }
        var userId = userIdDecrypted.Value;
        var isProtected = AccountScopePolicyHelper.IsSystemProtectedUser(_currentUser);

        if (!isProtected && userId == _currentUser.Id.Value)
        {
            return AccountScopePolicyHelper.Forbidden(
                _l,
                ErrorCodes.Forbidden,
                "identityContext.cannotGrantToSelf"
            );
        }

        Guid? targetTenantId = _currentUser.TenantId;
        if (_userRepository != null)
        {
            var targetUser = await _userRepository.GetWithRolesAsync(userId, ct);
            if (targetUser is null || targetUser.IsDeleted || !targetUser.IsActive)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
            }

            targetTenantId = targetUser.TenantId;

            if (!isProtected)
            {
                if (_dataScopeService != null)
                {
                    var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                        "identity_context.scopes_manage",
                        ct
                    );
                    if (!UserMutationScopeGuard.CanMutateAccount(targetUser, accessibleTenantIds))
                    {
                        return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
                    }
                }
                else if (
                    !_currentUser.TenantId.HasValue
                    || targetUser.TenantId != _currentUser.TenantId
                )
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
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
            UserId = userId,
            TenantId = targetTenantId,
            PermissionId = permission.Id,
            Scope = request.Scope,
            RecordScope = normalizedRecordScope,
            DelegationId = request.DelegationId,
            Reason = request.Reason,
            GrantedAt = DateTime.UtcNow,
            ExpiresAt = request.ExpiresAt,
            GrantedByUserId = _currentUser.Id.Value,
        };

        grant.MarkGranted();
        await _scopeGrants.AddAsync(grant, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        await ScopedAccessFollowUpHelper.ExecuteGrantFollowUpAsync(
            grant,
            _permissionCache,
            _scopeCacheStamp,
            _publisher,
            _logger
        );

        return _idEncryption.Encrypt(grant.Id);
    }
}
