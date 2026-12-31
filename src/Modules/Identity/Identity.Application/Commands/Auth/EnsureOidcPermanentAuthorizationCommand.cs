using Core.Application.Abstractions;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Persists or upgrades a permanent OpenIddict authorization bound to
/// <paramref name="PrincipalFamily"/> and <paramref name="TenantId"/>, returning its opaque identifier.
/// </summary>
[NaturallyIdempotent(
    "Idempotently creates or widens a durable OIDC authorization keyed by principal, client, and tenant during /connect/authorize."
)]
public sealed record EnsureOidcPermanentAuthorizationCommand(
    Guid UserId,
    string OpenIddictApplicationId,
    string PrincipalFamily,
    Guid? TenantId,
    IReadOnlyCollection<string> RequestedScopes
) : ICommand<string>, IPreAuthRlsRequest;
