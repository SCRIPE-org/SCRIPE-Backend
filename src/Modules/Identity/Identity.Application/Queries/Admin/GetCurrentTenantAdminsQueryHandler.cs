using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Handler for GetCurrentTenantAdminsQuery - returns admins for current user's tenant
/// If user is a super admin (TenantId = null), returns only system/super admins
/// </summary>
public sealed class GetCurrentTenantAdminsQueryHandler
    : IRequestHandler<GetCurrentTenantAdminsQuery, Result<PagedResult<AdminListResponse>>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentTenantAdminsQueryHandler"/>.
    /// </summary>
    /// <param name="adminRepository">Repository for querying administrator entities.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    public GetCurrentTenantAdminsQueryHandler(
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        IMapper mapper
    )
    {
        _adminRepository = adminRepository;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    /// <summary>
    /// Handles <see cref="GetCurrentTenantAdminsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<PagedResult<AdminListResponse>>> Handle(
        GetCurrentTenantAdminsQuery request,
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
