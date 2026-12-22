using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.User;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.User;

/// <summary>
/// Handler for GetAdminsQuery - returns admins based on user's data scope
/// </summary>
public sealed class GetUsersQueryHandler
    : IRequestHandler<GetUsersQuery, Result<PagedResult<UserListResponse>>>
{
    private readonly IUserRepository _adminRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAdminsQueryHandler"/>.
    /// </summary>
    /// <param name="adminRepository">Repository for querying administrator entities.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    public GetUsersQueryHandler(
        IUserRepository adminRepository,
        IDataScopeService dataScopeService,
        IMapper mapper
    )
    {
        _adminRepository = adminRepository;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
    }

    /// <summary>
    /// Handles <see cref="GetAdminsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<PagedResult<UserListResponse>>> Handle(
        GetUsersQuery request,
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

        var dtos = _mapper.Map<List<UserListResponse>>(result.Items);

        // Compute CanModify for each admin
        await ComputeCanModify(dtos, result.Items, ct);

        return new PagedResult<UserListResponse>(
            dtos,
            result.TotalCount,
            request.Page,
            request.PageSize
        );
    }

    private async Task ComputeCanModify(
        List<UserListResponse> dtos,
        IReadOnlyList<Identity.Domain.Entities.User> entities,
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
                // System super admin — check system super admin count
                systemAdminCount ??= await _adminRepository.CountSystemAdminsAsync(ct);
                isLastInScope = entity.IsSuperAdmin && systemAdminCount <= 1;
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
