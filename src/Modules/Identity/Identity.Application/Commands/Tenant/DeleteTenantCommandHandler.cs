using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handler for DeleteTenantCommand
/// Supports cascade soft delete of entire tenant hierarchy including Users, Admins, and Roles.
/// </summary>
public sealed class DeleteTenantCommandHandler : IRequestHandler<DeleteTenantCommand, Result>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly IFeatureChecker _featureChecker;
    private readonly ITenantQuotaService _quotaService;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly ITenantDomainRepository _tenantDomainRepository;
    private readonly ILocalizer _l;
    private readonly ITenantGuardianService? _guardianService;
    private readonly IStaticNavigationCatalogInvalidator? _catalogInvalidator;
    private readonly IVerifiedOriginEvaluator? _verifiedOriginEvaluator;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteTenantCommandHandler"/> class.
    /// </summary>
    public DeleteTenantCommandHandler(
        ITenantRepository tenantRepository,
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        IAuditService auditService,
        ICurrentUser currentUser,
        IAdminPermissionCache permissionCache,
        IFeatureChecker featureChecker,
        ITenantQuotaService quotaService,
        ITenantPermissionRepository tenantPermissionRepository,
        ITenantDomainRepository tenantDomainRepository,
        ILocalizer localizer,
        ITenantGuardianService? guardianService = null,
        IStaticNavigationCatalogInvalidator? catalogInvalidator = null,
        IVerifiedOriginEvaluator? verifiedOriginEvaluator = null
    )
    {
        _tenantRepository = tenantRepository;
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _auditService = auditService;
        _currentUser = currentUser;
        _permissionCache = permissionCache;
        _featureChecker = featureChecker;
        _quotaService = quotaService;
        _tenantPermissionRepository = tenantPermissionRepository;
        _tenantDomainRepository = tenantDomainRepository;
        _l = localizer;
        _guardianService = guardianService;
        _catalogInvalidator = catalogInvalidator;
        _verifiedOriginEvaluator = verifiedOriginEvaluator;
    }

    /// <summary>
    /// Handles the delete tenant operation.
    /// </summary>
    public async Task<Result> Handle(DeleteTenantCommand request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
            );
        }
        var id = idDecrypted.Value;

        if (!_currentUser.HasPermission("tenants.delete") || !_currentUser.CanAccessTenant(id))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var tenant = await _tenantRepository.GetByIdAsync(id, ["ChildTenants"], ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.delete",
            ct
        );
        if (accessibleTenantIds != null)
        {
            if (!accessibleTenantIds.Contains(tenant.Id))
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }
        }

        if (tenant.IsInternal)
        {
            if (_guardianService is not null)
            {
                var guardResult = await _guardianService.ValidateTenantDeletion(tenant.Id, ct);
                if (guardResult.IsFailure)
                    return guardResult;
            }

            return Error.Forbidden(ErrorCodes.Forbidden, _l["tenant.internalDeleteForbidden"]);
        }

        var deletedBy = _currentUser.UserIdOrDefault;

        // Always cascade-delete the target tenant's own entities (admins, roles, users)
        var targetTenantIds = new List<Guid> { tenant.Id };

        // Check if tenant has children — require explicit CascadeChildren
        if (tenant.ChildTenants?.Count > 0)
        {
            if (!request.CascadeChildren)
            {
                var childCount = await _tenantRepository.GetDescendantCountAsync(tenant.Id, ct);
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["tenant.cannotDeleteWithDescendants", new { count = childCount }]
                );
            }

            // Feature gate: cascade delete must be enabled for this tenant's plan
            if (_currentUser.TenantId.HasValue)
            {
                var cascadeEnabled = await _featureChecker.IsEnabledAsync(
                    _currentUser.TenantId.Value,
                    "Identity.CascadeDelete.Enabled",
                    ct
                );
                if (!cascadeEnabled)
                {
                    return Error.Forbidden(ErrorCodes.Forbidden, _l["feature.notAvailable"]);
                }
            }

            // Permission gate: cascade delete requires separate permission
            if (!_currentUser.HasPermission("tenants.cascade_delete"))
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    _l["tenant.cascadeDeletePermissionRequired"]
                );
            }

            // CASCADE DELETE: Get all descendant tenant IDs using HierarchyPath
            var descendantIds = await _tenantRepository.GetDescendantIdsAsync(tenant.Id, ct);
            var descendants = new List<Identity.Domain.Entities.Tenant>();
            foreach (var descendantId in descendantIds.Reverse())
            {
                var descendant = await _tenantRepository.GetByIdAsync(descendantId, ct);
                if (descendant != null && !descendant.IsDeleted)
                {
                    if (descendant.IsInternal)
                    {
                        if (_guardianService is not null)
                        {
                            var guardResult = await _guardianService.ValidateTenantDeletion(
                                descendant.Id,
                                ct
                            );
                            if (guardResult.IsFailure)
                                return guardResult;
                        }

                        return Error.Forbidden(
                            ErrorCodes.Forbidden,
                            _l["tenant.internalDeleteForbidden"]
                        );
                    }

                    descendants.Add(descendant);
                }
            }

            targetTenantIds.AddRange(descendantIds);

            // Soft delete all descendant tenants (bottom-up for integrity)
            foreach (var descendant in descendants)
            {
                _tenantRepository.Delete(descendant);
            }
        }

        // Soft delete all users in the target tenant(s)
        var usersDeleted = await _userRepository.BulkSoftDeleteByTenantIdsAsync(
            targetTenantIds,
            deletedBy,
            ct
        );

        // Soft delete all admins in the target tenant(s)
        var adminsDeleted = await _adminRepository.BulkSoftDeleteByTenantIdsAsync(
            targetTenantIds,
            deletedBy,
            ct
        );

        // Soft delete all roles in the target tenant(s)
        var rolesDeleted = await _roleRepository.BulkSoftDeleteByTenantIdsAsync(
            targetTenantIds,
            deletedBy,
            ct
        );

        // Log audit entry
        var auditDetails =
            targetTenantIds.Count > 1
                ? $"Cascade deleted tenant '{tenant.Name}' hierarchy: {targetTenantIds.Count - 1} child tenants, {usersDeleted} users, {adminsDeleted} admins, {rolesDeleted} roles"
                : $"Deleted tenant '{tenant.Name}': {usersDeleted} users, {adminsDeleted} admins, {rolesDeleted} roles";

        await _auditService.LogEntityChangeAsync(
            targetTenantIds.Count > 1
                ? AuditEventTypes.BulkTenantCascadeDelete
                : AuditEventTypes.Delete,
            "Tenant",
            tenant.Id.ToString(),
            auditDetails,
            null,
            null,
            ct
        );

        // GAP-M6 FIX: Clean up junction records that lack FK cascade delete.
        // Without this: TenantPermission rows become orphaned (unique constraint issues),
        // and TenantDomain rows keep domains "claimed" so new tenants can't use them.
        foreach (var tenantId in targetTenantIds)
        {
            await _tenantPermissionRepository.RemoveAllDirectAsync(tenantId, ct);
            await _tenantDomainRepository.SoftDeleteAllForTenantAsync(tenantId, ct);
        }

        // Finally delete the target tenant
        _tenantRepository.Delete(tenant);
        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate all cached permissions — tenant deletion affects multiple admins
        _permissionCache.InvalidateAll();
        _catalogInvalidator?.InvalidateTenantActivity();
        if (_verifiedOriginEvaluator is not null)
        {
            await _verifiedOriginEvaluator.EvictAllAsync(ct);
        }

        // Notify quota counter system of the deleted sub-tenant
        if (tenant.ParentTenantId.HasValue)
            await _quotaService.OnResourceDeletedAsync(
                tenant.ParentTenantId.Value,
                "subtenant",
                ct
            );

        return Result.Success();
    }
}
