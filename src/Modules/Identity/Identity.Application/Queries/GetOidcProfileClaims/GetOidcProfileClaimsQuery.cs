using Core.Application.Common;
using Identity.Application.Abstractions;

namespace Identity.Application.Queries.GetOidcProfileClaims;

/// <summary>
/// Query criteria record used to fetch records for get oidc profile claims query.
/// Contains fields such as UserId, Email, FirstName, LastName.
/// </summary>
public sealed record GetOidcProfileClaimsQuery(
    Guid UserId,
    bool IsOperationalUser,
    IEnumerable<string> Scopes
) : IQuery<Result<OidcProfileDto>>, IPreAuthRlsRequest;
