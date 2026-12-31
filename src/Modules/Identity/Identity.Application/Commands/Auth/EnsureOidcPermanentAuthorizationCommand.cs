using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Persists or upgrades a permanent OpenIddict authorization bound to
/// <paramref name="PrincipalFamily"/> and <paramref name="TenantId"/>, returning its opaque identifier.
/// </summary>
public sealed record EnsureOidcPermanentAuthorizationCommand(
    Guid UserId,
    string OpenIddictApplicationId,
    string PrincipalFamily,
    Guid? TenantId,
    IReadOnlyCollection<string> RequestedScopes
) : IRequest<Result<string>>, IPreAuthRlsRequest;
