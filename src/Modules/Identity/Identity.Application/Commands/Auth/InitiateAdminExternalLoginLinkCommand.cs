using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Starts a federated (OIDC / OAuth2 / SAML) account-linking flow for the signed-in administrator.
/// This replaces the removed raw email / ProviderKey linking endpoint: the external subject is only
/// ever learned from the IdP's own callback, bound to a server-signed <c>purpose = link</c> state
/// ticket that carries the caller's AdminId and TenantId. Requires an active Sudo elevation.
/// </summary>
/// <param name="IdentityProviderId">Encrypted identity provider id taken from <c>AvailableSsoProviders</c>.</param>
/// <param name="RedirectUri">Optional absolute frontend return/callback URL (validated server-side).</param>
/// <param name="DefaultCallbackUrl">Backend OIDC callback URL used when <paramref name="RedirectUri"/> is null.</param>
public sealed record InitiateAdminExternalLoginLinkCommand(
    string IdentityProviderId,
    string? RedirectUri,
    string DefaultCallbackUrl,
    string? ReturnOrigin = null,
    string? ReturnPath = null
)
    : ICommand<InitiateExternalLinkResultDto>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        ISovereignSudoProtectedCommand
{
    /// <summary>Gets the idempotency key for this request (link tickets are single-use, never replayed).</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>A link authorization URL embeds a one-time state; it must never be cached/replayed.</summary>
    public bool IsResponseCacheable => false;

    /// <inheritdoc />
    public string? StepUpToken => null;

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets the cache key prefixes invalidated by this command.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "Admin:", "AccountDossier:"];
}
