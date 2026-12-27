using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.User;

/// <summary>
/// Handler for SetUserActiveCommand
/// </summary>
public sealed class SetUserActiveCommandHandler : IRequestHandler<SetUserActiveCommand, Result>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly IAuditService _auditService;
    private readonly IUserPermissionCache _permissionCache;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="SetUserActiveCommandHandler"/>.
    /// </summary>
    public SetUserActiveCommandHandler(
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        IAuditService auditService,
        IUserPermissionCache permissionCache,
        ILocalizer localizer
    )
    {
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _auditService = auditService;
        _permissionCache = permissionCache;
        _l = localizer;
    }

    /// <summary>
    /// Activates or deactivates an operator account after validating scope and guardian rules.
    /// </summary>
    public async Task<Result> Handle(
        SetUserActiveCommand request,
        CancellationToken cancellationToken
    )
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("user") }]
            );
        }
        var id = idDecrypted.Value;

        var user = await _userRepository.GetWithRolesAsync(id, cancellationToken);
        if (user == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        // Validate Data Scope BEFORE RowVersion to prevent cross-tenant 409 existence oracles.
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "users.update",
            cancellationToken
        );
        if (!UserMutationScopeGuard.CanMutateAccount(user, accessibleTenantIds))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        if (
            request.RowVersion is { Length: > 0 }
            && user.RowVersion is { Length: > 0 }
            && !user.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The operator record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        // Guardian: Prevent deactivation of protected users
        if (!request.IsActive && (user.IsProtected || user.IsLastSuperUserInTenant))
        {
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.GuardianUserDeactivateBlocked,
                System.Text.Json.JsonSerializer.Serialize(
                    new { UserId = id, Username = user.Username }
                ),
                cancellationToken
            );
            return Error.Forbidden(
                ErrorCodes.UserProtected,
                _l["user.cannotDeactivateProtected"]
            );
        }

        user.IsActive = request.IsActive;
        // GetWithRolesAsync's projection is .AsNoTracking() — the mutation above is on a
        // detached instance EF isn't watching. Without this, SaveChangesAsync silently no-ops.
        //
        // Tenant/UserRoles were only needed for the scope/policy checks above — DbSet.Update()
        // walks the full entity graph and tries to re-attach them, but they're already tracked
        // elsewhere in this DbContext scope (confirmed live: caused ENTITY_OPERATION_CONFLICT
        // on Tenant). Clear them first so only the User row itself gets attached.
        user.Tenant = null;
        user.UserRoles = [];
        _userRepository.Update(user);
        user.AdvanceRowVersion();
        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The operator record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        // Invalidate cache on deactivation so permissions are immediately revoked
        if (!request.IsActive)
        {
            _permissionCache.InvalidateUser(id);
        }

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.UserStatusChanged,
            System.Text.Json.JsonSerializer.Serialize(
                new
                {
                    UserId = id,
                    Username = user.Username,
                    IsActive = request.IsActive,
                }
            ),
            cancellationToken
        );

        return Result.Success();
    }
}
