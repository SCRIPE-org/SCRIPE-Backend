using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.IdentityProvider;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Handler for testing an Identity Provider connection. Performs a REAL, protocol-specific verification
/// (never a fake success):
/// <list type="bullet">
/// <item><description>OIDC: fetches <c>.well-known/openid-configuration</c>, validates issuer/endpoints and fetches the JWKS.</description></item>
/// <item><description>OAuth2: verifies the authorization/token (and optional user-info) endpoints are reachable over HTTPS.</description></item>
/// <item><description>SAML: parses the IdP X.509 certificate, checks validity/expiry and probes the SSO URL.</description></item>
/// </list>
/// All outbound requests go through <see cref="IIdpConnectionProbe"/> (SSRF-hardened).
/// </summary>
public sealed partial class TestIdentityProviderConnectionCommandHandler
    : IRequestHandler<TestIdentityProviderConnectionCommand, Result<TestConnectionResult>>
{
    private static readonly TimeSpan CertificateExpiryWarning = TimeSpan.FromDays(30);

    private readonly IIdentityProviderRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IIdpConnectionProbe _probe;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of the <see cref="TestIdentityProviderConnectionCommandHandler"/> class.
    /// </summary>
    public TestIdentityProviderConnectionCommandHandler(
        IIdentityProviderRepository repository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IIdpConnectionProbe probe,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _l = localizer;
        _probe = probe;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Handles the test identity provider connection operation.
    /// </summary>
    public async Task<Result<TestConnectionResult>> Handle(
        TestIdentityProviderConnectionCommand request,
        CancellationToken ct
    )
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
            return Result.Failure<TestConnectionResult>(
                Error.NotFound("NotFound", _l.NotFound("identityProvider"))
            );

        var (scopeAllowed, scopeTenantId) = IdentityProviderScope.Resolve(
            _currentUser,
            request.TargetTenantId
        );
        if (!scopeAllowed)
            return Result.Failure<TestConnectionResult>(
                Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
            );

        var provider = await _repository.GetByIdAsync(idDecrypted.Value, ct);
        if (provider == null || !IdentityProviderScope.OwnsProvider(provider, scopeTenantId))
            return Result.Failure<TestConnectionResult>(
                Error.NotFound("NotFound", _l.NotFound("identityProvider"))
            );

        var protocol = (provider.Protocol ?? string.Empty).Trim().ToLowerInvariant();
        return protocol switch
        {
            "oidc" => await TestOidcAsync(provider, ct),
            "oauth2" => await TestOAuth2Async(provider, ct),
            "saml" => await TestSamlAsync(provider, ct),
            _ => Fail($"Unsupported protocol '{provider.Protocol}'."),
        };
    }

    private async Task<Result<TestConnectionResult>> TestOidcAsync(
        Identity.Domain.Entities.IdentityProvider provider,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(provider.Authority))
            return Fail("Authority URL is missing.");
        if (string.IsNullOrWhiteSpace(provider.ClientId))
            return Fail("Client ID is missing.");

        var authority = provider.Authority.Trim().TrimEnd('/');
        var discoveryAuthority =
            Identity.Application.Services.ExternalProviderTenantPolicy.NormalizeDiscoveryAuthority(
                authority
            );
        var discoveryUrl = discoveryAuthority + "/.well-known/openid-configuration";

        var discovery = await _probe.GetAsync(discoveryUrl, ct);
        if (!discovery.Reached)
            return Fail($"Could not fetch the discovery document: {discovery.Error}");
        if (!discovery.IsSuccessStatus)
            return Fail(
                $"Discovery document request returned HTTP {discovery.StatusCode} ({discoveryUrl})."
            );

        JsonElement root;
        try
        {
            using var doc = JsonDocument.Parse(discovery.Body ?? string.Empty);
            root = doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return Fail("The discovery document is not valid JSON.");
        }

        if (root.ValueKind != JsonValueKind.Object)
            return Fail("The discovery document is not a JSON object.");

        string? Read(string name) =>
            root.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String
                ? el.GetString()
                : null;

        var issuer = Read("issuer");
        var authorizationEndpoint = Read("authorization_endpoint");
        var tokenEndpoint = Read("token_endpoint");
        var userInfoEndpoint = Read("userinfo_endpoint");
        var jwksUri = Read("jwks_uri");

        if (string.IsNullOrWhiteSpace(issuer))
            return Fail("The discovery document has no 'issuer'.");
        if (
            string.IsNullOrWhiteSpace(authorizationEndpoint)
            || string.IsNullOrWhiteSpace(tokenEndpoint)
        )
            return Fail("The discovery document is missing the authorization or token endpoint.");
        if (string.IsNullOrWhiteSpace(jwksUri))
            return Fail("The discovery document has no 'jwks_uri' (ID token signature keys).");

        // OIDC Discovery 4.3: issuer MUST exactly match the Authority. Multi-tenant templates
        // (Entra ID "common"/"organizations") legitimately return a {tenantid} placeholder.
        var issuerMatches =
            string.Equals(issuer.TrimEnd('/'), authority, StringComparison.OrdinalIgnoreCase)
            || string.Equals(
                issuer.TrimEnd('/'),
                discoveryAuthority,
                StringComparison.OrdinalIgnoreCase
            )
            || issuer.Contains("{tenantid}", StringComparison.OrdinalIgnoreCase);
        if (!issuerMatches)
            return Fail(
                $"Issuer mismatch: the discovery document reports '{issuer}' but the configured Authority is '{authority}'."
            );

        var jwks = await _probe.GetAsync(jwksUri, ct);
        if (!jwks.Reached)
            return Fail($"Could not fetch the JWKS: {jwks.Error}");
        if (!jwks.IsSuccessStatus)
            return Fail($"JWKS request returned HTTP {jwks.StatusCode}.");

        var keyCount = 0;
        try
        {
            using var jwksDoc = JsonDocument.Parse(jwks.Body ?? string.Empty);
            if (
                jwksDoc.RootElement.ValueKind == JsonValueKind.Object
                && jwksDoc.RootElement.TryGetProperty("keys", out var keys)
                && keys.ValueKind == JsonValueKind.Array
            )
            {
                keyCount = keys.GetArrayLength();
            }
        }
        catch (JsonException)
        {
            return Fail("The JWKS document is not valid JSON.");
        }

        if (keyCount == 0)
            return Fail("The JWKS contains no signing keys.");

        var endpoints = new List<string> { "authorization", "token", $"jwks ({keyCount} keys)" };
        if (!string.IsNullOrWhiteSpace(userInfoEndpoint))
            endpoints.Add("userinfo");

        return new TestConnectionResult(
            IsSuccess: true,
            Message: "OIDC discovery document and JWKS verified.",
            DiscoveredIssuer: issuer,
            DiscoveredEndpoints: endpoints
        );
    }
}
