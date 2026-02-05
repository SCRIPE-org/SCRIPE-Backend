using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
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

    public GetTenantsQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        IMapper mapper
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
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
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.view", ct);

        var (items, totalCount) = await _tenantRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            parentId,
            request.Search,
            accessibleTenantIds,
            ct
        );

        var dtos = _mapper.Map<List<TenantListResponse>>(items);
        return new PagedResult<TenantListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
