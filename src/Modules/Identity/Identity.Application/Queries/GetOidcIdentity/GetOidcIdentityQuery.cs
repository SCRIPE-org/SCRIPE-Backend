using Core.Application.Common;
using Identity.Application.Abstractions;

namespace Identity.Application.Queries.GetOidcIdentity;

/// <summary>
/// Query criteria record used to fetch records for get oidc identity query.
/// Contains fields such as RefreshToken, Id.
/// </summary>
public sealed record GetOidcIdentityQuery(string RefreshToken)
    : IQuery<Result<OidcIdentityDto>>,
        IPreAuthRlsRequest;
