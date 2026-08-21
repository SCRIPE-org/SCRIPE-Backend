using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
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

        var admin = await _adminRepository.GetWithRolesAsync(id, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.delete",
            ct
        );
        if (accessibleTenantIds != null)
        {
            var adminTenantIds = admin
                .AdminRoles.Where(ar => ar.TenantId.HasValue)
                .Select(ar => ar.TenantId.GetValueOrDefault())
                .ToList();

            if (adminTenantIds.Count == 0 && accessibleTenantIds.Any())
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }

            if (
                adminTenantIds.Count > 0
                && !adminTenantIds.Any(tid => accessibleTenantIds.Contains(tid))
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }

            if (admin.AdminRoles.All(ar => !ar.TenantId.HasValue) && accessibleTenantIds.Any())
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }
        }

        // Guardian validation: block deletion of protected or last super admin
        var guardianResult = await _guardianService.ValidateAdminDeletion(id, ct);
        if (guardianResult.IsFailure)
        {
            return guardianResult;
        }

        // Store tenant ID before delete for flag recalculation
        var tenantId = admin.TenantId;

        // Wave 4 row 4.5. Raised BEFORE Delete and inside the same unit of work, so the
        // "identity.admin deleted" record reaches the outbox in the same transaction as the delete
        // itself — see User.RaiseDeletedEvent. Placed after the guardian check deliberately: a
        // deletion the guardian refuses has already returned above, so no event is ever recorded for
        // a delete that did not happen.
        admin.RaiseDeletedEvent();

        _adminRepository.Delete(admin);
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
