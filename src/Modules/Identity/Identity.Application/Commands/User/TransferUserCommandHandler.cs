using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.Commands;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.User;

/// <summary>
/// Handler for transferring user to another tenant
/// </summary>
public sealed partial class TransferUserCommandHandler
    : IRequestHandler<TransferUserCommand, Result>
{
    private readonly IUserRepository _userRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;
    private readonly ITenantGuardianService _guardianService;
    private readonly IUserPermissionCache _permissionCache;
    private readonly ILocalizer _l;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of the <see cref="TransferUserCommandHandler"/> class.
    /// </summary>
    public TransferUserCommandHandler(
        IUserRepository userRepository,
        ITenantRepository tenantRepository,
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        ITenantGuardianService guardianService,
        IUserPermissionCache permissionCache,
        ILocalizer localizer,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _userRepository = userRepository;
        _tenantRepository = tenantRepository;
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _guardianService = guardianService;
        _permissionCache = permissionCache;
        _l = localizer;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Validates source and target tenants/roles and transfers the operator within an atomic transaction.
    /// </summary>
    public async Task<Result> Handle(TransferUserCommand request, CancellationToken ct)
    {
        // 1. Validate User
        var decryptedUserIdOrNull = _idEncryption.TryDecrypt(request.UserId);
        if (decryptedUserIdOrNull is null)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("user") }]
            );
        }
        var decryptedUserId = decryptedUserIdOrNull.Value;

        // Use GetByIdIgnoreFiltersAsync to avoid loading roles (cleaner for delete)
        // AND to ignore global query filters (CRITICAL for Super User updates)
        Identity.Domain.Entities.User? user;
        using (
            _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "TransferUserCommandHandler.LoadSourceUser"
            )
        )
        {
            user = await _userRepository.GetByIdIgnoreFiltersAsync(decryptedUserId, ct);
        }

        if (user == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "users.transfer",
            ct
        );

        // Security: Prevent accessing users from other tenants
        // Note: Since we ignored filters, we MUST manually verify tenant access if not super user
        // But the Controller/Policy already ensures only authorized users reach here.
        // For extra safety:
        if (
            !_currentUser.HasPermissionForTenant("users.transfer", user.TenantId)
            || (
                accessibleTenantIds != null
                && (!user.TenantId.HasValue || !accessibleTenantIds.Contains(user.TenantId.Value))
            )
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        // Note: SuperUser status is handled automatically by the isSuperUser calculation below.
        // If transferring to a Tenant, isSuperUser becomes false.
        // If transferring to System (null tenant), isSuperUser becomes true.

        var targetResult = await ValidateTransferTargetsAsync(
            request,
            user,
            accessibleTenantIds,
            ct
        );
        if (targetResult.IsFailure)
            return targetResult.Error;

        var (targetTenant, targetRole) = targetResult.Value;

        // Execute in retriable transaction
        var oldTenantId = user.TenantId;

        Result txResult;
        try
        {
            txResult = await _unitOfWork.ExecuteInTransactionAsync<Result>(
                async (cancellationToken) =>
                {
                    using var _ = _rlsElevation?.Begin(
                        RlsElevationReason.PlatformCrossTenant,
                        "TransferUserCommandHandler.ExecuteTransfer"
                    );

                    // 4. Perform Transfer

                    // Step 1: Hard delete all existing roles and prior-tenant group memberships (direct DB operations)
                    await _userRepository.RemoveAllRolesAsync(user.Id, cancellationToken);
                    await _userRepository.RemoveAllUserGroupsAsync(user.Id, cancellationToken);

                    // Step 2: Determine new Username (KEEP ORIGINAL AS REQUESTED)
                    // User requested: "username must still the same"
                    var newUsername = user.Username;

                    // Check if username exists (sanity check — exclude self)
                    if (
                        await _userRepository.UsernameExistsAsync(
                            newUsername,
                            user.Id,
                            cancellationToken
                        )
                    )
                    {
                        return Error.Conflict(
                            ErrorCodes.AlreadyExists,
                            _l["validation.unique", new { field = _l["fields.username"] }]
                        );
                    }

                    // Step 3: Direct Update User (TenantId + IsSuperUser + Username)
                    // Auto-set IsSuperUser = true if moving to System (TargetTenant is null)
                    var isSuperUser = targetTenant == null;

                    await _userRepository.UpdateDirectAsync(
                        user.Id,
                        targetTenant?.Id,
                        isSuperUser,
                        newUsername,
                        cancellationToken
                    );

                    // Step 4: Direct Insert new UserRole via DbSet (NOT via navigation property!)
                    await _userRepository.AddRoleDirectAsync(
                        user.Id,
                        targetRole.Id,
                        targetTenant?.Id,
                        cancellationToken
                    );

                    return Result.Success();
                },
                ct
            );
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            // Reload entity
            Identity.Domain.Entities.User? currentUser;
            using (
                _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "TransferUserCommandHandler.ReloadOnConcurrencyConflict"
                )
            )
            {
                currentUser = await _userRepository.GetByIdIgnoreFiltersAsync(
                    decryptedUserId,
                    ct
                );
            }
            if (currentUser == null)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
            }

            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The operator record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        if (txResult.IsFailure)
            return txResult;

        // Post-commit: Recalculate cached flags for both source and target tenants
        using (
            _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "TransferUserCommandHandler.RecalculateGuardianFlags"
            )
        )
        {
            await _guardianService.RecalculateLastSuperUserFlags(oldTenantId, ct);
            if (targetTenant != null)
            {
                await _guardianService.RecalculateLastSuperUserFlags(targetTenant.Id, ct);
            }
        }

        // Post-commit: Audit Log
        await _auditService.WriteLogAsync(
            new AuditLog
            {
                EventType = "Transfer",
                EntityType = "User",
                EntityId = request.UserId,
                Metadata =
                    $"{{ \"details\": \"Transferred user from tenant {oldTenantId} to {targetTenant?.Id}\" }}",
                UserId = _currentUser.Id,
                Username = _currentUser.Username,
                IsOperationalUser = _currentUser.IsOperationalUser,
                Timestamp = DateTime.UtcNow,
            },
            ct
        );

        // Post-commit: Invalidate the user's permission cache — their entire role set has changed
        _permissionCache.InvalidateUser(decryptedUserId);

        return Result.Success();
    }
}
