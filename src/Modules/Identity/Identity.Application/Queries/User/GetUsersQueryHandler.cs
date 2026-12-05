using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.User;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.User;

/// <summary>
/// Handler for GetUsersQuery - paginated list of users with tenant filtering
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
    /// <param name="userRepository">Repository for querying user entities.</param>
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

        var (items, totalCount) =
            string.IsNullOrWhiteSpace(request.SortBy)
            && string.IsNullOrWhiteSpace(request.SortDirection)
                ? await _userRepository.GetPagedAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    request.IsActive,
                    accessibleTenantIds,
                    ct
                )
                : await _userRepository.GetPagedAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    request.IsActive,
                    accessibleTenantIds,
                    request.SortBy,
                    request.SortDirection,
                    ct
                );

        var dtos = _mapper.Map<List<UserListResponse>>(items);
        return new PagedResult<UserListResponse>(dtos, totalCount, request.Page, request.PageSize);
    }
}
