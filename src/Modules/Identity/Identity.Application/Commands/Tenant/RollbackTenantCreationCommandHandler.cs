using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handler for <see cref="RollbackTenantCreationCommand"/>.
/// No <c>[PermissionRequired]</c> gate applies here — this command is never routed
/// through an HTTP endpoint. It is sent directly, in-process, by
/// <c>TenantsController.CreateTenant</c> as a compensating action for its own
/// just-committed transaction, so it must not depend on the caller separately
/// holding "tenants.delete".
/// </summary>
public sealed class RollbackTenantCreationCommandHandler
    : IRequestHandler<RollbackTenantCreationCommand, Result>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ITenantQuotaService _quotaService;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly ITenantDomainRepository _tenantDomainRepository;
    private readonly IStaticNavigationCatalogInvalidator? _catalogInvalidator;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of the <see cref="RollbackTenantCreationCommandHandler"/> class.
    /// </summary>
    public RollbackTenantCreationCommandHandler(
        ITenantRepository tenantRepository,
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        IAdminPermissionCache permissionCache,
        ITenantQuotaService quotaService,
        ITenantPermissionRepository tenantPermissionRepository,
        ITenantDomainRepository tenantDomainRepository,
        IStaticNavigationCatalogInvalidator? catalogInvalidator = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _tenantRepository = tenantRepository;
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _permissionCache = permissionCache;
        _quotaService = quotaService;
        _tenantPermissionRepository = tenantPermissionRepository;
        _tenantDomainRepository = tenantDomainRepository;
        _catalogInvalidator = catalogInvalidator;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Handles the rollback tenant creation operation.
    /// </summary>
    public async Task<Result> Handle(RollbackTenantCreationCommand request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.TenantId);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
            return Result.Success(); // nothing to roll back

        var id = idDecrypted.Value;

        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.PlatformCrossTenant,
            "RollbackTenantCreation.CompensatingCleanup"
        );
        var tenant = await _tenantRepository.GetByIdAsync(id, ct);
        if (tenant == null || tenant.IsDeleted)
            return Result.Success(); // idempotent — already gone

        if (tenant.IsInternal)
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Internal company workspaces cannot be rolled back."
            );

        var parentTenantId = tenant.ParentTenantId;

        var adminsDeleted = await _adminRepository.BulkSoftDeleteByTenantIdsAsync([id], null, ct);
        var rolesDeleted = await _roleRepository.BulkSoftDeleteByTenantIdsAsync([id], null, ct);

        await _tenantPermissionRepository.RemoveAllDirectAsync(id, ct);
        await _tenantDomainRepository.SoftDeleteAllForTenantAsync(id, ct);

        _tenantRepository.Delete(tenant);
        await _unitOfWork.SaveChangesAsync(ct);

        _permissionCache.InvalidateAll();
        _catalogInvalidator?.InvalidateTenantActivity();

        // Reverse the quota counters CreateTenantCommandHandler incremented for this tenant.
        await _quotaService.OnResourceDeletedAsync(id, "admin", ct);
        await _quotaService.OnResourceDeletedAsync(id, "role", ct);
        await _quotaService.OnResourceDeletedAsync(id, "role", ct); // x2: super admin + default
        if (parentTenantId.HasValue)
            await _quotaService.OnResourceDeletedAsync(parentTenantId.Value, "subtenant", ct);

        try
        {
            await _auditService.LogSecurityEventAsync(
                "tenant.creation_rolled_back",
                $"Tenant '{tenant.Name}' ({tenant.Code}) auto-rolled-back after edition assignment "
                    + $"failed during creation ({adminsDeleted} admin(s), {rolesDeleted} role(s) removed). "
                    + "No subscription-less tenant was left behind.",
                ct
            );
        }
        catch
        {
            // Audit failure must not block the rollback itself.
        }

        return Result.Success();
    }
}
