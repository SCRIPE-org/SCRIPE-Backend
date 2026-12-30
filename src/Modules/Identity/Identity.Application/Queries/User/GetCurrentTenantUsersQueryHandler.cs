using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.User;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.User;

/// <summary>
/// Handler for GetCurrentTenantUsersQuery - returns users for current user's tenant
/// If user is a super user (TenantId = null), returns only system/super users
/// </summary>
public sealed class GetCurrentTenantUsersQueryHandler
    : IRequestHandler<GetCurrentTenantUsersQuery, Result<PagedResult<UserListResponse>>>
{
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentTenantUsersQueryHandler"/>.
    /// </summary>
    /// <param name="userRepository">Repository for querying operator entities.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    public GetCurrentTenantUsersQueryHandler(
        IUserRepository userRepository,
        ICurrentUser currentUser,
        IMapper mapper
    )
    {
        _userRepository = userRepository;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    /// <summary>
    /// Handles <see cref="GetCurrentTenantUsersQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<PagedResult<UserListResponse>>> Handle(
        GetCurrentTenantUsersQuery request,
        CancellationToken ct
    )
    {
        // Get current user's tenant ID
        var tenantId = _currentUser.TenantId;

        (IReadOnlyList<Identity.Domain.Entities.User> Items, int TotalCount) result;

        if (tenantId == null)
        {
            // System user (no tenant) - return only super users
            result = await _userRepository.GetPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                request.IsActive,
                accessibleTenantIds: null,
                systemUsersOnly: true, // Only return IsSuperUser=true AND TenantId=null
                ct
            );
        }
        else
        {
            // Tenant user - filter by current user's tenant only
            result = await _userRepository.GetPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                request.IsActive,
                accessibleTenantIds: new[] { tenantId.Value },
                systemUsersOnly: false,
                ct
            );
        }

        var dtos = _mapper.Map<List<UserListResponse>>(result.Items);

        // Compute CanModify for each user
        int scopeCount;
        if (tenantId == null)
        {
            // System scope — count system users
            scopeCount = await _userRepository.CountSystemUsersAsync(ct);
        }
        else
        {
            // Tenant scope — count tenant users
            scopeCount = await _userRepository.CountByTenantIdAsync(tenantId.Value, ct);
        }

        for (var i = 0; i < dtos.Count; i++)
        {
            var entity = result.Items[i];
            if (entity.IsProtected || scopeCount <= 1)
            {
                dtos[i] = dtos[i] with { CanModify = false };
            }
        }

        return new PagedResult<UserListResponse>(
            dtos,
            result.TotalCount,
            request.Page,
            request.PageSize
        );
    }
}
