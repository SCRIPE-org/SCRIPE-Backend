namespace Identity.Application.Abstractions;

/// <summary>
/// Server-side verified external link claims held inside an <see cref="ExternalAuthHandoffTicket"/>
/// so <c>ExternalLogins</c> persistence is deferred until the authenticated caller redeems the
/// handoff ticket and proves ownership of <see cref="UserId"/>.
/// </summary>
/// <param name="UserId">Operator ID verified from the original link-initiation ticket.</param>
/// <param name="IdentityProviderId">Target external identity provider identifier.</param>
/// <param name="ProviderName">Provider slug / canonical name.</param>
/// <param name="ProviderKey">Verified external subject or SAML NameID.</param>
/// <param name="Email">Optional verified external email claim.</param>
/// <param name="DisplayName">Optional display name returned by the external IdP.</param>
public sealed record ExternalAuthPendingLinkData(
    Guid UserId,
    Guid IdentityProviderId,
    string ProviderName,
    string ProviderKey,
    string? Email,
    string? DisplayName
);
