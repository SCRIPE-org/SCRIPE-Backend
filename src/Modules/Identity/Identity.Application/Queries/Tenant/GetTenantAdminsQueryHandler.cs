using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetTenantAdminsQuery - drill-down to view admins of a specific tenant
/// Requires: tenants.view_admins permission
/// </summary>
public sealed class GetTenantAdminsQueryHandler
    : IRequestHandler<GetTenantAdminsQuery, Result<PagedResult<AdminListResponse>>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    public GetTenantAdminsQueryHandler(
        IAdminRepository adminRepository,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _mapper = mapper;
        _l = localizer;
    }

    public async Task<Result<PagedResult<AdminListResponse>>> Handle(
        GetTenantAdminsQuery request,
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

        // Match the endpoint permission and tenant boundary. A null data scope can mean
        // unrestricted for tenantless principals, so it is not proof of tenant access.
        if (
            !_currentUser.HasPermission("tenants.view_admins")
            || !_currentUser.CanAccessTenant(tenantId)
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Verify tenant exists
        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Validate Data Scope - must have access to this tenant
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.view_admins",
            ct
        );
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant")); // Don't reveal existence
        }

        // Get admins for this specific tenant by passing single tenant ID as list
        var (items, totalCount) = await _adminRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            null, // isActive - don't filter by status
            [tenantId], // Filter to this specific tenant only
            false, // Not system admins only
            ct
        );

        var dtos = _mapper.Map<List<AdminListResponse>>(items);
        return new PagedResult<AdminListResponse>(dtos, totalCount, request.Page, request.PageSize);
    }
}
