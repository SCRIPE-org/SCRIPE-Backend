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
/// Handler for UpdateUserCommand
/// </summary>
public sealed class UpdateUserCommandHandler : IRequestHandler<UpdateUserCommand, Result>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ILocalizer _l;
    private readonly IAuditService? _auditService;
    private readonly IUserPermissionCache? _permissionCache;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateUserCommandHandler"/>.
    /// </summary>
    public UpdateUserCommandHandler(
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        ILocalizer localizer,
        IAuditService? auditService = null,
        IUserPermissionCache? permissionCache = null
    )
    {
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _l = localizer;
        _auditService = auditService;
        _permissionCache = permissionCache;
    }

    /// <summary>
    /// Updates profile fields and activation state for an existing operator.
    /// </summary>
    public async Task<Result> Handle(UpdateUserCommand request, CancellationToken ct)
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

        var user = await _userRepository.GetWithRolesAsync(id, ct);
        if (user == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        // Validate Data Scope BEFORE RowVersion to prevent cross-tenant 409 existence oracles.
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "users.update",
            ct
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

        if (request.IsActive == false && (user.IsProtected || user.IsLastSuperUserInTenant))
        {
            if (_auditService is not null)
            {
                await _auditService.LogSecurityEventAsync(
                    AuditEventTypes.GuardianUserDeactivateBlocked,
                    System.Text.Json.JsonSerializer.Serialize(
                        new { UserId = id, Username = user.Username }
                    ),
                    ct
                );
            }

            return Error.Forbidden(
                ErrorCodes.UserProtected,
                _l["user.cannotDeactivateProtected"]
            );
        }

        var wasActive = user.IsActive;
        var username = user.Username;

        if (request.FirstName != null)
            user.FirstName = request.FirstName;

        if (request.LastName != null)
            user.LastName = request.LastName;

        if (request.PhoneNumber != null)
            user.PhoneNumber = request.PhoneNumber;

        if (request.Email != null)
            user.Email = request.Email;

        if (request.Notes != null)
            user.Notes = request.Notes;

        if (request.IsActive.HasValue)
            user.IsActive = request.IsActive.Value;

        // GetWithRolesAsync's projection is .AsNoTracking() — the mutations above are on a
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
            await _unitOfWork.SaveChangesAsync(ct);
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

        if (request.IsActive.HasValue && wasActive != user.IsActive)
        {
            if (!user.IsActive)
            {
                _permissionCache?.InvalidateUser(id);
            }

            if (_auditService is not null)
            {
                await _auditService.LogSecurityEventAsync(
                    AuditEventTypes.UserStatusChanged,
                    System.Text.Json.JsonSerializer.Serialize(
                        new
                        {
                            UserId = id,
                            Username = username,
                            IsActive = user.IsActive,
                        }
                    ),
                    ct
                );
            }
        }

        return Result.Success();
    }
}
