using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to authenticate (or, for <see cref="ExternalAuthPurposes.Link"/>, link) an external SAML user.
/// Only the SAML ACS controller creates this command, after the assertion signature and the server-side state ticket were
/// verified; <see cref="LinkAdminId"/> / <see cref="LinkTenantId"/> always come from that ticket, never from the request.
/// </summary>
/// <param name="ProviderId">The identity provider the assertion came from.</param>
/// <param name="Subject">The SAML NameID (provider key).</param>
/// <param name="Email">The asserted e-mail address (empty when the assertion carries none).</param>
/// <param name="Name">The display name.</param>
/// <param name="IpAddress">The caller IP address.</param>
/// <param name="MfaSatisfied">Whether the validated AuthnContext proves multi-factor authentication.</param>
/// <param name="Purpose"><see cref="ExternalAuthPurposes.Login"/> or <see cref="ExternalAuthPurposes.Link"/>.</param>
/// <param name="LinkAdminId">For link: the admin that receives the external identity (from the ticket).</param>
/// <param name="LinkTenantId">For link: the tenant of that admin (from the ticket; <c>null</c> for platform admins).</param>
/// <param name="StaySignedIn">Persistent session flag carried from the initiating SAML state ticket.</param>
/// <param name="TargetTenantId">Optional target tenant identifier captured at initiation.</param>
/// <param name="ReturnOrigin">Optional validated return origin captured at initiation.</param>
/// <param name="ReturnPath">Optional sanitized relative return path captured at initiation.</param>
/// <param name="TargetTenantCode">Optional target tenant code captured at initiation.</param>
/// <param name="DeferLinkCommit">When true, anonymous SAML ACS validation defers writing <c>ExternalLogins</c> until authenticated handoff redemption.</param>
/// <param name="BrowserBindingHash">Optional 43-char base64url SHA-256 hash of the initiating first-party SSO browser binding nonce (<c>ASVS V10.2.2</c>).</param>
public sealed record AuthenticateExternalSamlUserCommand(
    Guid ProviderId,
    string Subject,
    string Email,
    string Name,
    string? IpAddress,
    bool MfaSatisfied = false,
    string Purpose = ExternalAuthPurposes.Login,
    Guid? LinkAdminId = null,
    Guid? LinkTenantId = null,
    bool StaySignedIn = false,
    Guid? TargetTenantId = null,
    string? ReturnOrigin = null,
    string? ReturnPath = null,
    string? TargetTenantCode = null,
    bool DeferLinkCommit = false,
    string? BrowserBindingHash = null
)
    : ICommand<SamlAuthResult>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when external SAML authentication succeeds.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Auth:", "Admin:", "CustomerAccount:", "AuthorizedNavigation:"];
}
