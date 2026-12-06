using Core.Application.Common;
using Identity.Application.Abstractions;

namespace Identity.Application.Queries.ValidateOidcClientCredentials;

/// <summary>
/// Query verifying that an <c>OAuthApplication</c> (and its owning tenant, if tenant-scoped)
/// is active and not soft-deleted before issuing a <c>client_credentials</c> token.
/// </summary>
public sealed record ValidateOidcClientCredentialsQuery(string ClientId)
    : IQuery<Result<OidcClientCredentialsValidationDto>>,
        IPreAuthRlsRequest;
