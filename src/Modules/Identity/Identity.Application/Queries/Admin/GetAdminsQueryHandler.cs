using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Handler for get admins query - uses IDataScopeService for tenant-scoped access
/// If TenantId is provided, it filters admins belonging to that specific tenant
/// </summary>
public sealed class GetAdminsQueryHandler
    : IQueryHandler<GetAdminsQuery, PagedResult<AdminListResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetAdminsQueryHandler(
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
        GetAdminsQuery request,
        CancellationToken ct
    )
    {
        IReadOnlyList<Guid>? accessibleTenantIds;

        // If a specific tenant is provided, use only that tenant (after validating access)
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            var decryptedTenantId = _idEncryption.Decrypt(request.TenantId);
            if (decryptedTenantId == Guid.Empty)
            {
                return Error.Validation("Invalid tenant ID");
            }

            // Verify the user has access to view admins for this tenant
            var userAccessibleTenants = await _dataScopeService.GetAccessibleTenantIdsAsync("admins.view", ct);
            if (userAccessibleTenants != null && !userAccessibleTenants.Contains(decryptedTenantId))
            {
                return Error.Forbidden("You don't have access to view admins for this tenant");
            }

            // Filter by the specific tenant only
            accessibleTenantIds = new[] { decryptedTenantId };
        }
        else
        {
            // No specific tenant - use user's data scope
            accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("admins.view", ct);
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

