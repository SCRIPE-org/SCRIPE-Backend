using Identity.Application.Abstractions;
using Core.Application.Common;

namespace Identity.Application.Queries.GetOidcIdentity;

/// <summary>
/// Query criteria record used to fetch records for get oidc identity query.
/// Contains fields such as RefreshToken, Id.
/// </summary>
public sealed record GetOidcIdentityQuery(string RefreshToken) : IQuery<Result<OidcIdentityDto>>,
    IPreAuthRlsRequest;
