using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetTenantByIdQuery
/// </summary>
public sealed class GetTenantByIdQueryHandler : IRequestHandler<GetTenantByIdQuery, Result<TenantResponse>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly IDataScopeService _dataScopeService;
    private readonly ILocalizer _l;
    private readonly ISubscriptionPricingSummary _pricingSummary;

    public GetTenantByIdQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        IDataScopeService dataScopeService,
        ILocalizer localizer,
        ISubscriptionPricingSummary pricingSummary
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _dataScopeService = dataScopeService;
        _l = localizer;
        _pricingSummary = pricingSummary;
    }

    public async Task<Result<TenantResponse>> Handle(
        GetTenantByIdQuery request,
        CancellationToken ct
    )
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

        var tenant = await _tenantRepository.GetByIdAsync(
            id,
            ["ParentTenant", "ChildTenants", "AdminRoles.Admin"],
            ct
        );
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.view",
            ct
        );
        if (accessibleTenantIds != null)
        {
            if (!accessibleTenantIds.Contains(tenant.Id))
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }
        }

        var response = _mapper.Map<TenantResponse>(tenant);

        // Enrich with pricing data from Entitlements (via Core interface)
        var pricing = await _pricingSummary.GetForTenantAsync(tenant.Id, ct);
        if (pricing != null)
        {
            response = response with
            {
                SubscriptionCurrency = pricing.SubscriptionCurrency,
                SubscriptionAmount = pricing.TotalAmount,
                SubscriptionAmountUsd = pricing.TotalAmountUsd,
                SubscriptionBillingCycle = pricing.BillingCycle,
                SubscriptionStatus = pricing.SubscriptionStatus,
                HasOverrideAdjustments = pricing.HasOverrideAdjustments,
            };
        }

        // Enrich with primary admin email (first active admin)
        var primaryAdminEmail = tenant.AdminRoles
            .Where(ar => ar.Admin != null && !ar.Admin.IsDeleted)
            .Select(ar => ar.Admin.Email)
            .FirstOrDefault();
        if (!string.IsNullOrEmpty(primaryAdminEmail))
        {
            response = response with { AdminEmail = primaryAdminEmail };
        }

        return response;
    }
}
