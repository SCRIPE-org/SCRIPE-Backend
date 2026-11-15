using Core.Application.Common;
using Identity.Application.Commands.Auth;

namespace Identity.Application.Queries.Auth;

/// <summary>
/// Query to retrieve all external identity provider accounts linked to an Admin.
/// </summary>
public sealed record GetAdminExternalLoginsQuery(Guid AdminId)
    : IQuery<Result<IReadOnlyList<ExternalLoginItemDto>>>;
