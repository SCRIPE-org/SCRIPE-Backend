using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for DeleteAdminCommand
/// </summary>
public sealed class DeleteAdminCommandHandler : IRequestHandler<DeleteAdminCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ITenantGuardianService _guardianService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ITenantQuotaService _quotaService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteAdminCommandHandler"/> class.
    /// </summary>
    public DeleteAdminCommandHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        ITenantGuardianService guardianService,
        IAdminPermissionCache permissionCache,
        ITenantQuotaService quotaService,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _guardianService = guardianService;
        _permissionCache = permissionCache;
        _quotaService = quotaService;
        _l = localizer;
    }

    /// <summary>
    /// Handles the delete admin operation.
    /// </summary>
    public async Task<Result> Handle(DeleteAdminCommand request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        }
        var id = idDecrypted.Value;

        var scopedAdmin = await _adminRepository.GetWithRolesAsync(id, ct);
        if (scopedAdmin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.delete",
            ct
        );
        if (!AdminMutationScopeGuard.CanMutateAccount(scopedAdmin, accessibleTenantIds))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Guardian validation: block deletion of protected or last super admin
        var guardianResult = await _guardianService.ValidateAdminDeletion(id, ct);
        if (guardianResult.IsFailure)
        {
            return guardianResult;
        }

        // Store tenant ID before delete for flag recalculation
        var tenantId = scopedAdmin.TenantId;

        // Re-load as a clean tracked entity (GetWithRolesAsync is AsNoTracking and projects
        // shared Tenant/Role references across multiple AdminRoles, which triggers EF Core
        // duplicate-key tracking exceptions on DbSet.Remove).
        var entityToDelete = await _adminRepository.GetByIdTrackedIgnoreFiltersAsync(id, ct);
        if (entityToDelete == null)
        {
            scopedAdmin.Tenant = null;
            scopedAdmin.AdminRoles.Clear();
            scopedAdmin.AdminUserGroups.Clear();
            entityToDelete = scopedAdmin;
        }
        else if (entityToDelete.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Raised BEFORE Delete and inside the same unit of work, so the
        // "identity.admin deleted" record reaches the outbox in the same transaction as the delete
        // itself — see User.RaiseDeletedEvent. Placed after the guardian check deliberately: a
        // deletion the guardian refuses has already returned above, so no event is ever recorded for
        // a delete that did not happen.
        entityToDelete.RaiseDeletedEvent();

        _adminRepository.Delete(entityToDelete);
        await _unitOfWork.SaveChangesAsync(ct);

        // Immediately revoke cached permissions for the deleted admin
        _permissionCache.InvalidateAdmin(id);

        // Recalculate cached flags after deletion
        await _guardianService.RecalculateLastSuperAdminFlags(tenantId, ct);

        // Notify quota counter system of the deleted admin
        if (tenantId.HasValue)
            await _quotaService.OnResourceDeletedAsync(tenantId.Value, "admin", ct);

        return Result.Success();
    }
}
