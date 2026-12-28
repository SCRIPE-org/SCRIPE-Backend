using Core.Application.Common;
using Identity.Application.Commands.Auth;

namespace Identity.Application.Queries.Auth;

/// <summary>
/// Query to retrieve all external identity provider accounts linked to a customer account.
/// </summary>
public sealed record GetCustomerAccountExternalLoginsQuery(Guid CustomerAccountId)
    : IQuery<Result<IReadOnlyList<ExternalLoginItemDto>>>;
