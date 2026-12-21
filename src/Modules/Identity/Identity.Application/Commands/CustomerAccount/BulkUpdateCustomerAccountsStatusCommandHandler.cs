using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Executes the business operations for processing the <see cref="BulkUpdateCustomerAccountsStatusCommand"/>.
/// Integrates with localized response codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class BulkUpdateCustomerAccountsStatusCommandHandler
    : IRequestHandler<BulkUpdateCustomerAccountsStatusCommand, Result<int>>
{
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IDataScopeService? _dataScopeService;
    private readonly IFeatureChecker? _featureChecker;

    /// <summary>
    /// Initializes a new instance of <see cref="BulkUpdateCustomerAccountsStatusCommandHandler"/>.
    /// </summary>
    public BulkUpdateCustomerAccountsStatusCommandHandler(
        ICustomerAccountRepository customerAccountRepository,
        IAdminRepository adminRepository,
        ITenantRepository tenantRepository,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IDataScopeService? dataScopeService = null,
        IFeatureChecker? featureChecker = null
    )
    {
        _customerAccountRepository = customerAccountRepository;
        _adminRepository = adminRepository;
        _tenantRepository = tenantRepository;
        _currentUser = currentUser;
        _l = localizer;
        _dataScopeService = dataScopeService;
        _featureChecker = featureChecker;
    }

    /// <summary>
    /// Bulk activates or deactivates matching end users within accessible tenant scope.
    /// </summary>
    public async Task<Result<int>> Handle(
        BulkUpdateCustomerAccountsStatusCommand request,
        CancellationToken ct
    )
    {
        // 1. Get Current Admin ID
        if (_currentUser.Id == null)
            return Result.Failure<int>(
                Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["auth.notAuthenticated"])
            );

        if (_featureChecker != null && _currentUser.TenantId.HasValue)
        {
            var isEnabled = await _featureChecker.IsEnabledAsync(
                _currentUser.TenantId.Value,
                "Identity.BulkOperations.Enabled",
                ct
            );
            if (!isEnabled)
                return AccountScopePolicyHelper.Forbidden(
                    _l,
                    ErrorCodes.Forbidden,
                    "feature.bulkNotAvailable"
                );
        }

        if (request.Ids is not null && !request.Ids.Any())
            return 0;

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);

        if (admin == null || admin.IsDeleted || !admin.IsActive)
            return Result.Failure<int>(
                Error.Unauthorized(ErrorCodes.NotFound, _l.NotFound("admin"))
            );

        // 2. Check Permissions / Scoping
        IEnumerable<Guid>? allowedTenantIds = null;
        var isProtected = AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser);

        if (_dataScopeService != null)
        {
            var scopedIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "customer-accounts.update",
                ct
            );
            if (scopedIds != null)
            {
                if (scopedIds.Count == 0)
                    return 0;
                allowedTenantIds = scopedIds;
            }
            else if (!isProtected)
            {
                return AccountScopePolicyHelper.Forbidden(_l);
            }
        }
        else
        {
            var isGlobal = isProtected && admin.AdminRoles.Any(ar => ar.TenantId == null);

            if (!isGlobal)
            {
                var explicitlyAssignedTenantIds = admin
                    .AdminRoles.Where(ar => ar.TenantId.HasValue)
                    .Select(ar => ar.TenantId!.Value)
                    .Distinct()
                    .ToList();

                var allAllowedTenants = new HashSet<Guid>();

                foreach (var tenantId in explicitlyAssignedTenantIds)
                {
                    allAllowedTenants.Add(tenantId);
                    var subtree = await _tenantRepository.GetSubtreeAsync(tenantId, ct);
                    foreach (var t in subtree)
                    {
                        allAllowedTenants.Add(t.Id);
                    }
                }

                if (allAllowedTenants.Count == 0)
                    return 0;

                allowedTenantIds = allAllowedTenants;
            }
        }

        var count = await _customerAccountRepository.BulkUpdateStatusAsync(
            request.Ids,
            request.IsActive,
            allowedTenantIds,
            request.Search,
            request.CurrentStatus,
            ct
        );

        return count;
    }
}
