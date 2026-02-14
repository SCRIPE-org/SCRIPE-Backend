using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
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
        IMapper mapper
    )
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
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.view",
            ct
        );

        var result = await _adminRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IsActive,
            accessibleTenantIds,
            systemAdminsOnly: false,
            ct
        );

        var dtos = _mapper.Map<List<AdminListResponse>>(result.Items);

        // Compute CanModify for each admin
        await ComputeCanModify(dtos, result.Items, ct);

        return new PagedResult<AdminListResponse>(
            dtos,
            result.TotalCount,
            request.Page,
            request.PageSize
        );
    }

    private async Task ComputeCanModify(
        List<AdminListResponse> dtos,
        IReadOnlyList<Identity.Domain.Entities.Admin> entities,
        CancellationToken ct
    )
    {
        // Pre-fetch counts by tenant to avoid N+1 queries
        var tenantCounts = new Dictionary<Guid, int>();
        int? systemAdminCount = null;

        for (var i = 0; i < dtos.Count; i++)
        {
            var entity = entities[i];

            // Protected admins cannot be modified
            if (entity.IsProtected)
            {
                dtos[i] = dtos[i] with { CanModify = false };
                continue;
            }

            // Check if this is the last admin in their scope
            bool isLastInScope;

            if (entity.TenantId == null)
            {
                // System admin — check system admin count
                systemAdminCount ??= await _adminRepository.CountSystemAdminsAsync(ct);
                isLastInScope = systemAdminCount <= 1;
            }
            else
            {
                // Tenant admin — check tenant admin count
                if (!tenantCounts.TryGetValue(entity.TenantId.Value, out var count))
                {
                    count = await _adminRepository.CountByTenantIdAsync(entity.TenantId.Value, ct);
                    tenantCounts[entity.TenantId.Value] = count;
                }
                isLastInScope = count <= 1;
            }

            if (isLastInScope)
            {
                dtos[i] = dtos[i] with { CanModify = false };
            }
        }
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
    private readonly ILocalizer _l;

    public GetAdminsByTenantIdQueryHandler(
        IAdminRepository adminRepository,
        IDataScopeService dataScopeService,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _dataScopeService = dataScopeService;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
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
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
            );
        }

        // Verify the user has access to view admins for this tenant
        var userAccessibleTenants = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.view",
            ct
        );
        if (userAccessibleTenants != null && !userAccessibleTenants.Contains(tenantId))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        // Filter by the specific tenant only
        var result = await _adminRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IsActive,
            new[] { tenantId },
            systemAdminsOnly: false,
            ct
        );

        var dtos = _mapper.Map<List<AdminListResponse>>(result.Items);

        // Compute CanModify — all admins are in the same tenant
        var tenantAdminCount = await _adminRepository.CountByTenantIdAsync(tenantId, ct);
        for (var i = 0; i < dtos.Count; i++)
        {
            var entity = result.Items[i];
            if (entity.IsProtected || tenantAdminCount <= 1)
            {
                dtos[i] = dtos[i] with { CanModify = false };
            }
        }

        return new PagedResult<AdminListResponse>(
            dtos,
            result.TotalCount,
            request.Page,
            request.PageSize
        );
    }
}

/// <summary>
/// Handler for GetMyTenantAdminsQuery - returns admins for current user's tenant
/// If user is a super admin (TenantId = null), returns only system/super admins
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
        IMapper mapper
    )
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

        (IReadOnlyList<Identity.Domain.Entities.Admin> Items, int TotalCount) result;

        if (tenantId == null)
        {
            // System admin (no tenant) - return only super admins
            result = await _adminRepository.GetPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                request.IsActive,
                accessibleTenantIds: null,
                systemAdminsOnly: true, // Only return IsSuperAdmin=true AND TenantId=null
                ct
            );
        }
        else
        {
            // Tenant admin - filter by current user's tenant only
            result = await _adminRepository.GetPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                request.IsActive,
                accessibleTenantIds: new[] { tenantId.Value },
                systemAdminsOnly: false,
                ct
            );
        }

        var dtos = _mapper.Map<List<AdminListResponse>>(result.Items);

        // Compute CanModify for each admin
        int scopeCount;
        if (tenantId == null)
        {
            // System scope — count system admins
            scopeCount = await _adminRepository.CountSystemAdminsAsync(ct);
        }
        else
        {
            // Tenant scope — count tenant admins
            scopeCount = await _adminRepository.CountByTenantIdAsync(tenantId.Value, ct);
        }

        for (var i = 0; i < dtos.Count; i++)
        {
            var entity = result.Items[i];
            if (entity.IsProtected || scopeCount <= 1)
            {
                dtos[i] = dtos[i] with { CanModify = false };
            }
        }

        return new PagedResult<AdminListResponse>(
            dtos,
            result.TotalCount,
            request.Page,
            request.PageSize
        );
    }
}
