using Core.Application.Common;
using Identity.Application.DTOs.CustomerAccount;

namespace Identity.Application.Queries.CustomerAccount;

/// <summary>
/// Query to get paginated list of customer accounts
/// </summary>
public sealed record GetCustomerAccountsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<CustomerAccountListResponse>>>;
