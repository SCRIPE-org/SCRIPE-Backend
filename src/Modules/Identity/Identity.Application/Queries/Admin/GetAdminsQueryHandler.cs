using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Handler for GetAdminsQuery - returns admins based on user's data scope
/// </summary>
public sealed class GetAdminsQueryHandler
    : IQueryHandler<GetAdminsQuery, PagedResult<AdminListResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;

    public GetAdminsQueryHandler(
        IAdminRepository adminRepository,
        IDataScopeService dataScopeService,
        IMapper mapper)
    {
        _adminRepository = adminRepository;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<AdminListResponse>>> Handle(
        GetAdminsQuery request,
        CancellationToken ct
    )
    {
        // Get accessible tenant IDs based on user's data scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("admins.view", ct);

        var result = await _adminRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IsActive,
            accessibleTenantIds,
            ct
        );

        var dtos = _mapper.Map<List<AdminListResponse>>(result.Items);
        return new PagedResult<AdminListResponse>(dtos, result.TotalCount, request.Page, request.PageSize);
    }
}

/// <summary>
/// Handler for GetAdminsByTenantIdQuery - returns admins for a specific tenant
/// </summary>
public sealed class GetAdminsByTenantIdQueryHandler
    : IQueryHandler<GetAdminsByTenantIdQuery, PagedResult<AdminListResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetAdminsByTenantIdQueryHandler(
        IAdminRepository adminRepository,
        IDataScopeService dataScopeService,
        IIdEncryptionService idEncryption,
        IMapper mapper)
    {
        _adminRepository = adminRepository;
        _dataScopeService = dataScopeService;
        _idEncryption = idEncryption;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<AdminListResponse>>> Handle(
        GetAdminsByTenantIdQuery request,
        CancellationToken ct
    )
    {
        // Decrypt and validate tenant ID
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
        {
            return Error.Validation("Invalid tenant ID");
        }

        // Verify the user has access to view admins for this tenant
        var userAccessibleTenants = await _dataScopeService.GetAccessibleTenantIdsAsync("admins.view", ct);
        if (userAccessibleTenants != null && !userAccessibleTenants.Contains(tenantId))
        {
            return Error.Forbidden("You don't have access to view admins for this tenant");
        }

        // Filter by the specific tenant only
        var result = await _adminRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IsActive,
            new[] { tenantId },
            ct
        );

        var dtos = _mapper.Map<List<AdminListResponse>>(result.Items);
        return new PagedResult<AdminListResponse>(dtos, result.TotalCount, request.Page, request.PageSize);
    }
}

/// <summary>
/// Handler for GetMyTenantAdminsQuery - returns admins for current user's tenant
/// If user has no tenant (system admin), returns system admins with global roles
/// </summary>
public sealed class GetMyTenantAdminsQueryHandler
    : IQueryHandler<GetMyTenantAdminsQuery, PagedResult<AdminListResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;

    public GetMyTenantAdminsQueryHandler(
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        IMapper mapper)
    {
        _adminRepository = adminRepository;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<AdminListResponse>>> Handle(
        GetMyTenantAdminsQuery request,
        CancellationToken ct
    )
    {
        // Get current user's tenant ID
        var tenantId = _currentUser.TenantId;
        
        IReadOnlyList<Guid>? accessibleTenantIds;
        
        if (tenantId == null)
        {
            // System admin - return admins with global/system roles (no specific tenant)
            // Pass null to get all admins or use data scope service
            // Passing null means "no restriction" - super admin access
            accessibleTenantIds = null;
        }
        else
        {
            // Filter by current user's tenant only
            accessibleTenantIds = new[] { tenantId.Value };
        }

        var result = await _adminRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IsActive,
            accessibleTenantIds,
            ct
        );

        var dtos = _mapper.Map<List<AdminListResponse>>(result.Items);
        return new PagedResult<AdminListResponse>(dtos, result.TotalCount, request.Page, request.PageSize);
    }
}
