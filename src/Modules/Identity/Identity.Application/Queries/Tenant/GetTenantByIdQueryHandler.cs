using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetTenantByIdQuery
/// </summary>
public sealed class GetTenantByIdQueryHandler : IQueryHandler<GetTenantByIdQuery, TenantResponse>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly IDataScopeService _dataScopeService;

    public GetTenantByIdQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        IDataScopeService dataScopeService
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result<TenantResponse>> Handle(
        GetTenantByIdQuery request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid tenant ID");
        }

        var tenant = await _tenantRepository.GetByIdAsync(
            id,
            ["ParentTenant", "ChildTenants", "AdminRoles"],
            ct
        );
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound("Tenant not found");
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.view", ct);
        if (accessibleTenantIds != null)
        {
            if (!accessibleTenantIds.Contains(tenant.Id))
            {
                return Error.NotFound("Tenant not found");
            }
        }

        return _mapper.Map<TenantResponse>(tenant);
    }
}
