using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetTenantStatsQuery - get dashboard statistics for a tenant
/// Requires dashboard.view for the caller's own tenant or tenants.view_details
/// for an accessible tenant, matching the TenantsController route policy.
/// </summary>
public sealed class GetTenantStatsQueryHandler
    : IRequestHandler<GetTenantStatsQuery, Result<TenantStatsResponse>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ISubscriptionPricingSummary _pricingSummary;

    /// <summary>
    /// Initializes a new instance of <see cref="GetTenantStatsQueryHandler"/>.
    /// </summary>
    /// <param name="tenantRepository">Repository for querying tenant aggregates and hierarchy relationships.</param>
    /// <param name="adminRepository">Repository for querying administrator entities.</param>
    /// <param name="roleRepository">Repository for querying role and role-permission assignments.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    /// <param name="pricingSummary">Provider for pricing context and currency configuration.</param>
    public GetTenantStatsQueryHandler(
        ITenantRepository tenantRepository,
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ISubscriptionPricingSummary pricingSummary
    )
    {
        _tenantRepository = tenantRepository;
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _l = localizer;
        _pricingSummary = pricingSummary;
    }

    /// <summary>
    /// Handles <see cref="GetTenantStatsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<TenantStatsResponse>> Handle(
        GetTenantStatsQuery request,
        CancellationToken ct
    )
    {
        var tenantIdDecrypted = _idEncryption.TryDecrypt(request.TenantId);
        if (tenantIdDecrypted is null || tenantIdDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
            );
        }
        var tenantId = tenantIdDecrypted.Value;

        // Match the detailed or own-dashboard permission that authorizes the API route.
        // A general tenants.view scope can be narrower than tenants.view_details and
        // must not veto a valid administrative detail request (or grant one by itself).
        var hasDetailsAccess =
            _currentUser.HasPermission("tenants.view_details")
            && _currentUser.CanAccessTenant(tenantId)
            && await IsWithinPermissionScopeAsync("tenants.view_details", tenantId, ct);
        var hasOwnDashboardAccess =
            !hasDetailsAccess
            && _currentUser.TenantId == tenantId
            && _currentUser.HasPermission("dashboard.view")
            && await IsWithinPermissionScopeAsync("dashboard.view", tenantId, ct);
        if (!hasDetailsAccess && !hasOwnDashboardAccess)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Verify tenant exists
        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Fetch counts sequentially (DbContext is not thread-safe, cannot use Task.WhenAll)
        var adminsCount = await _adminRepository.CountByTenantIdAsync(tenantId, ct);
        var rolesCount = await _roleRepository.CountByTenantIdAsync(tenantId, ct);
        var subTenantsCount = await _tenantRepository.CountChildrenAsync(tenantId, ct);
        var permissionsCount = await _tenantRepository.CountAvailablePermissionsAsync(tenantId, ct);

        // Fetch pricing data from Entitlements (via Core interface)
        var pricing = await _pricingSummary.GetForTenantAsync(tenantId, ct);

        return new TenantStatsResponse
        {
            AdminsCount = adminsCount,
            RolesCount = rolesCount,
            SubTenantsCount = subTenantsCount,
            PermissionsCount = permissionsCount,
            // Pricing fields (null if Entitlements module not deployed)
            SubscriptionCurrency = pricing?.SubscriptionCurrency,
            SubscriptionAmount = pricing?.TotalAmount,
            SubscriptionAmountUsd = pricing?.TotalAmountUsd,
            SubscriptionBillingCycle = pricing?.BillingCycle,
            SubscriptionStatus = pricing?.SubscriptionStatus,
            SubscriptionEndDate = pricing?.SubscriptionEndDate,
            OverrideCount = pricing?.HasOverrideAdjustments == true ? 1 : 0,
        };
    }

    private async Task<bool> IsWithinPermissionScopeAsync(
        string permissionCode,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            permissionCode,
            ct
        );
        return accessibleTenantIds is null || accessibleTenantIds.Contains(tenantId);
    }
}
