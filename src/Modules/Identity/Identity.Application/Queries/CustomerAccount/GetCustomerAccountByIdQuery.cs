using Core.Application.Common;
using Identity.Application.DTOs.CustomerAccount;

namespace Identity.Application.Queries.CustomerAccount;

/// <summary>
/// Query to get customer account by ID
/// </summary>
public sealed record GetCustomerAccountByIdQuery(string Id)
    : IQuery<Result<CustomerAccountResponse>>;
