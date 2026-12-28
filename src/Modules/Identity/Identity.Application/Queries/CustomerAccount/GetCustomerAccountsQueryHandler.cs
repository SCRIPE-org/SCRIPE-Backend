using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.CustomerAccount;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.CustomerAccount;

/// <summary>
/// Handler for GetCustomerAccountsQuery - paginated list of customer accounts with tenant filtering
/// </summary>
public sealed class GetCustomerAccountsQueryHandler
    : IRequestHandler<GetCustomerAccountsQuery, Result<PagedResult<CustomerAccountListResponse>>>
{
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCustomerAccountsQueryHandler"/>.
    /// </summary>
    /// <param name="customerAccountRepository">Repository for querying customer accounts.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    public GetCustomerAccountsQueryHandler(
        ICustomerAccountRepository customerAccountRepository,
        IDataScopeService dataScopeService,
        IMapper mapper
    )
    {
        _customerAccountRepository = customerAccountRepository;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
    }

    /// <summary>
    /// Handles <see cref="GetCustomerAccountsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<PagedResult<CustomerAccountListResponse>>> Handle(
        GetCustomerAccountsQuery request,
        CancellationToken ct
    )
    {
        // Get accessible tenant IDs based on the caller's data scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "customer-accounts.view",
            ct
        );

        var (items, totalCount) =
            string.IsNullOrWhiteSpace(request.SortBy)
            && string.IsNullOrWhiteSpace(request.SortDirection)
                ? await _customerAccountRepository.GetPagedAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    request.IsActive,
                    accessibleTenantIds,
                    ct
                )
                : await _customerAccountRepository.GetPagedAsync(
                    request.Page,
                    request.PageSize,
                    request.Search,
                    request.IsActive,
                    accessibleTenantIds,
                    request.SortBy,
                    request.SortDirection,
                    ct
                );

        var dtos = _mapper.Map<List<CustomerAccountListResponse>>(items);
        return new PagedResult<CustomerAccountListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
