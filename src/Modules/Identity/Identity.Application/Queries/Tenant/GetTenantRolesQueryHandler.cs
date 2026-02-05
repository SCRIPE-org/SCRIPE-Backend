using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Role;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetTenantRolesQuery - drill-down to view roles of a specific tenant
/// Requires: tenants.view_roles permission
/// </summary>
public sealed class GetTenantRolesQueryHandler
    : IQueryHandler<GetTenantRolesQuery, PagedResult<RoleListResponse>>
{
    private readonly IRoleRepository _roleRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;

    public GetTenantRolesQueryHandler(
        IRoleRepository roleRepository,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        IMapper mapper
    )
    {
        _roleRepository = roleRepository;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<RoleListResponse>>> Handle(
        GetTenantRolesQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
        {
            return Error.NotFound("Invalid tenant ID");
        }

        // Verify tenant exists
        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound("Tenant not found");
        }

        // Validate Data Scope - must have access to this tenant
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("tenants.view_roles", ct);
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId))
        {
            return Error.NotFound("Tenant not found"); // Don't reveal existence
        }

        // Get roles for this specific tenant
        var (items, totalCount) = await _roleRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            tenantId,       // Filter to this specific tenant
            request.Search,
            [tenantId],     // Also pass as accessible tenant to satisfy data scope validation
            ct
        );

        var dtos = _mapper.Map<List<RoleListResponse>>(items);
        return new PagedResult<RoleListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
