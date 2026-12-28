using Core.Application.Common;
using Identity.Application.DTOs.CustomerAccount;

namespace Identity.Application.Queries.CustomerAccount;

/// <summary>
/// Retrieves the authenticated customer account.
/// </summary>
public sealed record GetCurrentCustomerAccountQuery() : IQuery<Result<CustomerAccountResponse>>;
