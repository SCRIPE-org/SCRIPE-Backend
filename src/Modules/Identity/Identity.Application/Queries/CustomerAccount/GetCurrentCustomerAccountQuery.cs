using Core.Application.Common;
using Identity.Application.DTOs.CustomerAccount;

namespace Identity.Application.Queries.CustomerAccount;

/// <summary>
/// Query to get current user (for authenticated users)
/// </summary>
public sealed record GetCurrentCustomerAccountQuery() : IQuery<Result<CustomerAccountResponse>>;
