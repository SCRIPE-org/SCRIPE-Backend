using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetTenantStatsQuery - get dashboard statistics for a tenant
/// Requires: tenants.view permission
/// </summary>
public sealed class GetTenantStatsQueryHandler
    : IRequestHandler<GetTenantStatsQuery, Result<TenantStatsResponse>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly ILocalizer _l;
    private readonly ISubscriptionPricingSummary _pricingSummary;

    public GetTenantStatsQueryHandler(
        ITenantRepository tenantRepository,
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        ILocalizer localizer,
        ISubscriptionPricingSummary pricingSummary
    )
    {
        _tenantRepository = tenantRepository;
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _l = localizer;
        _pricingSummary = pricingSummary;
    }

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

        // Verify tenant exists
        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Validate Data Scope - must have access to this tenant
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.view",
            ct
        );
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant")); // Don't reveal existence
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
}
