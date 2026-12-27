using Core.Application.Common;
using Identity.Application.Commands.Auth;

namespace Identity.Application.Queries.Auth;

/// <summary>
/// Query to retrieve all external identity provider accounts linked to an User.
/// </summary>
public sealed record GetUserExternalLoginsQuery(Guid UserId)
    : IQuery<Result<IReadOnlyList<ExternalLoginItemDto>>>;
