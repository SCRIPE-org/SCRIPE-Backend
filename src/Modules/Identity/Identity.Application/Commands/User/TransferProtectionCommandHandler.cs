using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.User;

/// <summary>
/// Handler for TransferProtectionCommand.
/// Transfers the IsProtected flag from the current protected user to the target user.
/// Automatically assigns the Tenant Super User role to the target user to prevent Guardian Rule A-003 violations.
/// </summary>
public sealed class TransferProtectionCommandHandler
    : IRequestHandler<TransferProtectionCommand, Result>
{
    private readonly IUserRepository _userRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly ITenantGuardianService _guardianService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IUserPermissionCache _permissionCache;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="TransferProtectionCommandHandler"/> class.
    /// </summary>
    public TransferProtectionCommandHandler(
        IUserRepository userRepository,
        IRoleRepository roleRepository,
        ITenantGuardianService guardianService,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IUserPermissionCache permissionCache,
        ILocalizer localizer
    )
    {
        _userRepository = userRepository;
        _roleRepository = roleRepository;
        _guardianService = guardianService;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _permissionCache = permissionCache;
        _l = localizer;
    }

    /// <summary>
    /// Handles the transfer protection operation.
    /// </summary>
    public async Task<Result> Handle(TransferProtectionCommand request, CancellationToken ct)
    {
        // Decrypt ID
        var toIdDecrypted = _idEncryption.TryDecrypt(request.ToUserId);

        if (toIdDecrypted is null || toIdDecrypted == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("user") }]
            );
        var toId = toIdDecrypted.Value;

        // Load target user
        var toUser = await _userRepository.GetByIdIgnoreFiltersAsync(toId, ct);
        if (toUser == null || toUser.IsDeleted || !toUser.IsActive)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        // GetByIdIgnoreFiltersAsync bypasses the tenant filter — without this check, any user
        // holding the ordinary users.update permission could make an arbitrary user in an
        // arbitrary OTHER tenant the new protected guardian of that tenant. Mirrors
        // TransferUserCommandHandler's "Security: Prevent accessing users from other tenants"
        // check. See SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-8.
        if (_currentUser.TenantId.HasValue)
        {
            if (toUser.TenantId != _currentUser.TenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
            }
        }
        else if (!_currentUser.IsSystemProtectedUser)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        // Load the currently protected user for this tenant scope
        var fromUser = await _userRepository.GetProtectedUserAsync(toUser.TenantId, ct);

        if (fromUser == null)
            return Error.NotFound(ErrorCodes.NotFound, _l["user.noProtectedUserFound"]);

        var isOwnerOrProtected =
            _currentUser.IsSystemProtectedUser
            || (_currentUser.Id.HasValue && _currentUser.Id.Value == fromUser.Id);
        var hasAssignRoles =
            _currentUser.IsSystemProtectedUser
            || _currentUser.HasPermissionForTenant("users.assign_roles", toUser.TenantId);
        if (!isOwnerOrProtected || !hasAssignRoles)
            return AccountScopePolicyHelper.Forbidden(_l);

        if (fromUser.Id == toUser.Id)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = _l.Entity("user") }]
            );

        // Target must not already be protected
        if (toUser.IsProtected)
            return Error.Validation(
                ErrorCodes.AlreadyExists,
                _l["entity.alreadyExists", new { entity = _l.Entity("user") }]
            );

        // Find the Tenant Super User role for this scope
        var superUserRole = await _roleRepository.GetTenantSuperUserRoleAsync(
            toUser.TenantId,
            ct
        );
        if (superUserRole == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

        if (superUserRole.Code == "SYSTEM_SUPER_USER" && !_currentUser.IsSystemProtectedUser)
        {
            return AccountScopePolicyHelper.Forbidden(
                _l,
                ErrorCodes.Forbidden,
                "role.protectedRoleExclusive"
            );
        }

        // Execute in retriable transaction
        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result>(
            async (cancellationToken) =>
            {
                // 1. Perform the transfer
                fromUser.IsProtected = false;
                toUser.IsProtected = true;

                _userRepository.Update(fromUser);
                _userRepository.Update(toUser);

                // 2. Assign Tenant Super User role to the new user (if they don't already have it)
                // We use AddRoleDirectAsync to bypass entity tracking complexities during transfer
                var currentRoleIds = await _userRepository.GetRoleIdsForUserAsync(
                    toUser.Id,
                    cancellationToken
                );
                if (!currentRoleIds.Contains(superUserRole.Id))
                {
                    await _userRepository.AddRoleDirectAsync(
                        toUser.Id,
                        superUserRole.Id,
                        toUser.TenantId,
                        cancellationToken
                    );
                }

                return Result.Success();
            },
            ct
        );

        if (txResult.IsFailure)
            return txResult;

        _permissionCache.InvalidateUser(fromUser.Id);
        _permissionCache.InvalidateUser(toUser.Id);

        // 3. Recalculate Guardian Flags (must be done after commit)
        await _guardianService.RecalculateLastSuperUserFlags(toUser.TenantId, ct);

        return Result.Success();
    }
}
