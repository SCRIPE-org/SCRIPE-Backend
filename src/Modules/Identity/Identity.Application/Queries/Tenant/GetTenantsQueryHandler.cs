using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetTenantsQuery - with tenant access filtering
/// </summary>
public sealed class GetTenantsQueryHandler
    : IQueryHandler<GetTenantsQuery, PagedResult<TenantListResponse>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;
    private readonly ISubscriptionPricingSummary _pricingSummary;

    public GetTenantsQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        IMapper mapper,
        ISubscriptionPricingSummary pricingSummary
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
        _pricingSummary = pricingSummary;
    }

    public async Task<Result<PagedResult<TenantListResponse>>> Handle(
        GetTenantsQuery request,
        CancellationToken ct
    )
    {
        Guid? parentId = null;
        if (!string.IsNullOrEmpty(request.ParentTenantId))
        {
            parentId = _idEncryption.Decrypt(request.ParentTenantId);
        }

        // Get accessible tenant IDs based on user's scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.view",
            ct
        );

        var (items, totalCount) = await _tenantRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            parentId,
            request.Search,
            accessibleTenantIds,
            ct
        );

        var dtos = _mapper.Map<List<TenantListResponse>>(items);

        // Enrich with pricing data from Entitlements (batch — avoids N+1)
        var tenantIds = items.Select(t => t.Id).ToList();
        var pricingMap = await _pricingSummary.GetForTenantsAsync(tenantIds, ct);

        for (int i = 0; i < dtos.Count; i++)
        {
            var tenantId = items[i].Id;
            if (pricingMap.TryGetValue(tenantId, out var pricing))
            {
                dtos[i] = dtos[i] with
                {
                    SubscriptionCurrency = pricing.SubscriptionCurrency,
                    SubscriptionAmount = pricing.TotalAmount,
                    SubscriptionStatus = pricing.SubscriptionStatus,
                };
            }
        }

        return new PagedResult<TenantListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
