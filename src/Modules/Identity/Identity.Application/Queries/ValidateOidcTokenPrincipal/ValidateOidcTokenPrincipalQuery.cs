using Identity.Application.Abstractions;
using Core.Application.Common;

namespace Identity.Application.Queries.ValidateOidcTokenPrincipal;

/// <summary>
/// Query verifying that an OpenIddict authorization-code or refresh-token principal
/// (and optionally the calling OAuth application) is still active, not locked out,
/// and belongs to an active non-suspended tenant before minting new tokens.
/// </summary>
public sealed record ValidateOidcTokenPrincipalQuery(
    Guid SubjectId,
    bool IsAdmin,
    string? ClientId = null
) : IQuery<Result>,
    IPreAuthRlsRequest;
