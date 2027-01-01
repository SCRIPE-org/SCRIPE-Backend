using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;

namespace Identity.Application.Queries.GetOidcPermanentAuthorization;

/// <summary>
/// Checks whether a principal (<c>UserId + PrincipalFamily + TenantId</c>) already holds a valid
/// permanent OpenIddict authorization for <paramref name="OpenIddictApplicationId"/> and whether
/// it covers <paramref name="RequestedScopes"/>.
/// </summary>
public sealed record GetOidcPermanentAuthorizationQuery(
    Guid UserId,
    string OpenIddictApplicationId,
    string PrincipalFamily,
    Guid? TenantId,
    IReadOnlyCollection<string> RequestedScopes
) : IQuery<Result<OidcPermanentAuthorizationStatusDto>>, IPreAuthRlsRequest;
