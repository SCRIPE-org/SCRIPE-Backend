using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handler for DeleteTenantCommand
/// Supports cascade soft delete of entire tenant hierarchy including Users, CustomerAccounts, and Roles.
/// </summary>
public sealed class DeleteTenantCommandHandler : IRequestHandler<DeleteTenantCommand, Result>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IUserRepository _userRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;
    private readonly IUserPermissionCache _permissionCache;
    private readonly IFeatureChecker _featureChecker;
    private readonly ITenantQuotaService _quotaService;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly ITenantDomainRepository _tenantDomainRepository;
    private readonly ILocalizer _l;
    private readonly ITenantGuardianService? _guardianService;
    private readonly IStaticNavigationCatalogInvalidator? _catalogInvalidator;
    private readonly IVerifiedOriginEvaluator? _verifiedOriginEvaluator;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteTenantCommandHandler"/> class.
    /// </summary>
    public DeleteTenantCommandHandler(
        ITenantRepository tenantRepository,
        IUserRepository userRepository,
        IRoleRepository roleRepository,
        ICustomerAccountRepository customerAccountRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        IAuditService auditService,
        ICurrentUser currentUser,
        IUserPermissionCache permissionCache,
        IFeatureChecker featureChecker,
        ITenantQuotaService quotaService,
        ITenantPermissionRepository tenantPermissionRepository,
        ITenantDomainRepository tenantDomainRepository,
        ILocalizer localizer,
        ITenantGuardianService? guardianService = null,
        IStaticNavigationCatalogInvalidator? catalogInvalidator = null,
        IVerifiedOriginEvaluator? verifiedOriginEvaluator = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _tenantRepository = tenantRepository;
        _userRepository = userRepository;
        _roleRepository = roleRepository;
        _customerAccountRepository = customerAccountRepository;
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
        _rlsElevation = rlsElevation;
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

        // Always cascade-delete the target tenant's own entities (users, roles, users)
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

        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.PlatformCrossTenant,
            "DeleteTenant.AuthorizedCascadeDelete"
        );
        var customerAccountsDeleted = await _customerAccountRepository.BulkSoftDeleteByTenantIdsAsync(
            targetTenantIds,
            deletedBy,
            ct
        );
        var usersDeleted = await _userRepository.BulkSoftDeleteByTenantIdsAsync(
            targetTenantIds,
            deletedBy,
            ct
        );
        var rolesDeleted = await _roleRepository.BulkSoftDeleteByTenantIdsAsync(
            targetTenantIds,
            deletedBy,
            ct
        );

        var auditDetails =
            targetTenantIds.Count > 1
                ? $"Cascade deleted tenant '{tenant.Name}' hierarchy: {targetTenantIds.Count - 1} child tenants, {customerAccountsDeleted} customer accounts, {usersDeleted} users, {rolesDeleted} roles"
                : $"Deleted tenant '{tenant.Name}': {customerAccountsDeleted} customer accounts, {usersDeleted} users, {rolesDeleted} roles";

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

        foreach (var tenantId in targetTenantIds)
        {
            await _tenantPermissionRepository.RemoveAllDirectAsync(tenantId, ct);
            await _tenantDomainRepository.SoftDeleteAllForTenantAsync(tenantId, ct);
        }

        _tenantRepository.Delete(tenant);
        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate all cached permissions — tenant deletion affects multiple users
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
