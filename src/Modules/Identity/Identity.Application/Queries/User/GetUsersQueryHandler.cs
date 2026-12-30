using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.User;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.User;

/// <summary>
/// Handler for GetUsersQuery - returns users based on user's data scope
/// </summary>
public sealed class GetUsersQueryHandler
    : IRequestHandler<GetUsersQuery, Result<PagedResult<UserListResponse>>>
{
    private readonly IUserRepository _userRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;

    /// <summary>
    /// Initializes a new instance of <see cref="GetUsersQueryHandler"/>.
    /// </summary>
    /// <param name="userRepository">Repository for querying operator entities.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    public GetUsersQueryHandler(
        IUserRepository userRepository,
        IDataScopeService dataScopeService,
        IMapper mapper
    )
    {
        _userRepository = userRepository;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
    }

    /// <summary>
    /// Handles <see cref="GetUsersQuery"/> and returns the query output.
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
            "users.view",
            ct
        );

        var result = await _userRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IsActive,
            accessibleTenantIds,
            systemUsersOnly: false,
            ct
        );

        var dtos = _mapper.Map<List<UserListResponse>>(result.Items);

        // Compute CanModify for each user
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
        int? systemUserCount = null;

        for (var i = 0; i < dtos.Count; i++)
        {
            var entity = entities[i];

            // Protected users cannot be modified
            if (entity.IsProtected)
            {
                dtos[i] = dtos[i] with { CanModify = false };
                continue;
            }

            // Check if this is the last user in their scope
            bool isLastInScope;

            if (entity.TenantId == null)
            {
                // System super user — check system super user count
                systemUserCount ??= await _userRepository.CountSystemUsersAsync(ct);
                isLastInScope = entity.IsSuperUser && systemUserCount <= 1;
            }
            else
            {
                // Tenant user — check tenant user count
                if (!tenantCounts.TryGetValue(entity.TenantId.Value, out var count))
                {
                    count = await _userRepository.CountByTenantIdAsync(entity.TenantId.Value, ct);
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
