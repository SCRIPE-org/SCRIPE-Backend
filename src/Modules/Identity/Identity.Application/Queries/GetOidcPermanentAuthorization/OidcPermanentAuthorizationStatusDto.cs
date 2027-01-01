namespace Identity.Application.Queries.GetOidcPermanentAuthorization;

/// <summary>
/// Summary of an existing valid permanent OpenIddict authorization matching a principal and client.
/// </summary>
/// <param name="HasExistingAuthorization">True when a matching valid permanent authorization exists.</param>
/// <param name="CoversAllRequestedScopes">True when the existing authorization already covers all requested scopes.</param>
/// <param name="AuthorizationId">OpenIddict identifier of the matched authorization, if any.</param>
public sealed record OidcPermanentAuthorizationStatusDto(
    bool HasExistingAuthorization,
    bool CoversAllRequestedScopes,
    string? AuthorizationId
);
