using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.User;

/// <summary>
/// Handler for DeleteUserCommand
/// </summary>
public sealed class DeleteUserCommandHandler : IRequestHandler<DeleteUserCommand, Result>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ITenantGuardianService _guardianService;
    private readonly IUserPermissionCache _permissionCache;
    private readonly ITenantQuotaService _quotaService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteUserCommandHandler"/> class.
    /// </summary>
    public DeleteUserCommandHandler(
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        ITenantGuardianService guardianService,
        IUserPermissionCache permissionCache,
        ITenantQuotaService quotaService,
        ILocalizer localizer
    )
    {
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _guardianService = guardianService;
        _permissionCache = permissionCache;
        _quotaService = quotaService;
        _l = localizer;
    }

    /// <summary>
    /// Handles the delete user operation.
    /// </summary>
    public async Task<Result> Handle(DeleteUserCommand request, CancellationToken ct)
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

        var scopedUser = await _userRepository.GetWithRolesAsync(id, ct);
        if (scopedUser == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "users.delete",
            ct
        );
        if (!UserMutationScopeGuard.CanMutateAccount(scopedUser, accessibleTenantIds))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        // Guardian validation: block deletion of protected or last super user
        var guardianResult = await _guardianService.ValidateUserDeletion(id, ct);
        if (guardianResult.IsFailure)
        {
            return guardianResult;
        }

        // Store tenant ID before delete for flag recalculation
        var tenantId = scopedUser.TenantId;

        // Re-load as a clean tracked entity (GetWithRolesAsync is AsNoTracking and projects
        // shared Tenant/Role references across multiple UserRoles, which triggers EF Core
        // duplicate-key tracking exceptions on DbSet.Remove).
        var entityToDelete = await _userRepository.GetByIdTrackedIgnoreFiltersAsync(id, ct);
        if (entityToDelete == null)
        {
            scopedUser.Tenant = null;
            scopedUser.UserRoles.Clear();
            scopedUser.UserGroupMemberships.Clear();
            entityToDelete = scopedUser;
        }
        else if (entityToDelete.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        // Raised BEFORE Delete and inside the same unit of work, so the
        // "identity.user deleted" record reaches the outbox in the same transaction as the delete
        // itself — see User.RaiseDeletedEvent. Placed after the guardian check deliberately: a
        // deletion the guardian refuses has already returned above, so no event is ever recorded for
        // a delete that did not happen.
        entityToDelete.RaiseDeletedEvent();

        _userRepository.Delete(entityToDelete);
        await _unitOfWork.SaveChangesAsync(ct);

        // Immediately revoke cached permissions for the deleted user
        _permissionCache.InvalidateUser(id);

        // Recalculate cached flags after deletion
        await _guardianService.RecalculateLastSuperUserFlags(tenantId, ct);

        // Notify quota counter system of the deleted user
        if (tenantId.HasValue)
            await _quotaService.OnResourceDeletedAsync(tenantId.Value, "user", ct);

        return Result.Success();
    }
}
