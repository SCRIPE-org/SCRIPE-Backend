using System.Security.Claims;
using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.GetOidcIdentity;
using Identity.Application.Queries.GetOidcProfileClaims;
using Identity.Application.Queries.OAuthApplication;
using Identity.Domain.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace API.UnitTests.Controllers;

/// <summary>
/// Unit tests locking in the HTTP redirect and JSON contracts of <see cref="SamlClientController"/> and
/// <see cref="SamlServerController"/> (validated frontend origin, zero secrets in query strings, link callback,
/// hybrid 2FA challenge passthrough and <c>OidcSession</c> browser auth on <c>/saml/sso</c>).
/// </summary>
public sealed class SamlControllersTests
{
    private const string PlatformOrigin = "https://app.scripe.test";
    private const string TenantOrigin = "https://acme.scripe.test";

    private static (
        SamlClientController Controller,
        ISamlClientService SamlClient,
        ISender Mediator,
        ICacheService Cache,
        IExternalRedirectUriValidator RedirectValidator
    ) CreateClientController()
    {
        var samlClient = Substitute.For<ISamlClientService>();
        var mediator = Substitute.For<ISender>();
        var cache = Substitute.For<ICacheService>();
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var urlResolver = Substitute.For<ITenantUrlResolver>();
        urlResolver.GetPlatformUrl(Arg.Any<string>()).Returns(PlatformOrigin);

        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator.IsAllowedAsync(TenantOrigin, Arg.Any<CancellationToken>()).Returns(true);
        redirectValidator
            .IsAllowedAsync(PlatformOrigin, Arg.Any<CancellationToken>())
            .Returns(true);

        var controller = new SamlClientController(
            samlClient,
            mediator,
            cache,
            localizer,
            urlResolver,
            redirectValidator,
            NullLogger<SamlClientController>.Instance
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        return (controller, samlClient, mediator, cache, redirectValidator);
    }

    private static (
        SamlServerController Controller,
        ISamlServerService SamlServer,
        ISender Mediator,
        ICacheService Cache,
        IAuthenticationService AuthService
    ) CreateServerController(string method = "GET", string queryString = "")
    {
        var samlServer = Substitute.For<ISamlServerService>();
        var mediator = Substitute.For<ISender>();
        var cache = Substitute.For<ICacheService>();
        var authService = Substitute.For<IAuthenticationService>();

        var services = new ServiceCollection();
        services.AddSingleton(authService);

        var httpContext = new DefaultHttpContext
        {
            RequestServices = services.BuildServiceProvider(),
        };
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("api.scripe.test");
        httpContext.Request.Method = method;
        httpContext.Request.Path = "/api/v1/auth/saml/sso";
        if (!string.IsNullOrEmpty(queryString))
            httpContext.Request.QueryString = new QueryString(queryString);

        var controller = new SamlServerController(
            samlServer,
            mediator,
            cache,
            NullLogger<SamlServerController>.Instance
        )
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        return (controller, samlServer, mediator, cache, authService);
    }

    // ── SamlClientController ───────────────────────────────────────────────

    [Fact]
    public async Task Acs_ValidLogin_RedirectsToValidatedTenantOriginWithCodeAndStateOnly()
    {
        var (controller, samlClient, mediator, cache, _) = CreateClientController();
        var providerId = Guid.NewGuid();
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, "sub-1"),
                new Claim(ClaimTypes.Email, "alice@acme.test"),
                new Claim(ClaimTypes.Name, "Alice"),
            ])
        );
        var ticket = new ExternalAuthStateTicket
        {
            Protocol = "saml",
            IdentityProviderId = providerId,
            Purpose = ExternalAuthPurposes.Login,
            ReturnOrigin = TenantOrigin,
        };
        samlClient
            .ValidateAssertionAsync(
                providerId,
                Arg.Any<HttpRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                SamlAssertionResult.Success(
                    principal,
                    ticket,
                    mfaSatisfied: true,
                    "urn:mfa",
                    TenantOrigin
                )
            );

        mediator
            .Send(Arg.Any<AuthenticateExternalSamlUserCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new SamlAuthResult(
                        AccessToken: "secret-jwt",
                        RefreshToken: "secret-refresh",
                        Type: "user",
                        SubscriptionStatus: "Active",
                        GracePhase: null,
                        EditionName: "Pro"
                    )
                )
            );

        var action = await controller.AssertionConsumerService(providerId, CancellationToken.None);

        var redirect = action.Should().BeOfTypeAndWhich<RedirectResult>().Subject;
        redirect.Url.Should().StartWith($"{TenantOrigin}/sso/saml/callback?code=");
        redirect.Url.Should().Contain("&state=");
        redirect.Url.Should().NotContain("secret-jwt");
        redirect.Url.Should().NotContain("secret-refresh");

        await cache
            .Received(1)
            .SetAsync(
                Arg.Is<string>(k => k.StartsWith("saml-login-code:", StringComparison.Ordinal)),
                Arg.Is<SamlPendingLoginData>(d =>
                    d.AccessToken == "secret-jwt" && d.RefreshToken == "secret-refresh"
                ),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Acs_ValidLink_RedirectsToValidatedOriginWithLinkedFlagAndNeverCachesTokens()
    {
        var (controller, samlClient, mediator, cache, _) = CreateClientController();
        var providerId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        var principal = new ClaimsPrincipal(
            new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, "sub-link"),
                new Claim(ClaimTypes.Email, "alice@acme.test"),
            ])
        );
        var ticket = new ExternalAuthStateTicket
        {
            Protocol = "saml",
            IdentityProviderId = providerId,
            Purpose = ExternalAuthPurposes.Link,
            LinkUserId = userId,
            LinkTenantId = tenantId,
            ReturnOrigin = TenantOrigin,
        };
        samlClient
            .ValidateAssertionAsync(
                providerId,
                Arg.Any<HttpRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(SamlAssertionResult.Success(principal, ticket, false, null, TenantOrigin));

        AuthenticateExternalSamlUserCommand? sent = null;
        mediator
            .Send(
                Arg.Do<AuthenticateExternalSamlUserCommand>(c => sent = c),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new SamlAuthResult(
                        string.Empty,
                        string.Empty,
                        "user",
                        null,
                        null,
                        null,
                        Linked: true
                    )
                )
            );

        var action = await controller.AssertionConsumerService(providerId, CancellationToken.None);

        var redirect = action.Should().BeOfTypeAndWhich<RedirectResult>().Subject;
        redirect.Url.Should().Be($"{TenantOrigin}/sso/saml/callback?linked=1");
        sent.Should().NotBeNull();
        sent!.Purpose.Should().Be(ExternalAuthPurposes.Link);
        sent.LinkUserId.Should().Be(userId);
        sent.LinkTenantId.Should().Be(tenantId);

        await cache
            .DidNotReceive()
            .SetAsync(
                Arg.Any<string>(),
                Arg.Any<SamlPendingLoginData>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Acs_DisallowedReturnOrigin_FallsBackToTenantOriginNeverOpenRedirects()
    {
        var (controller, samlClient, _, _, redirectValidator) = CreateClientController();
        var providerId = Guid.NewGuid();
        redirectValidator
            .IsAllowedAsync("https://evil.attacker.test", Arg.Any<CancellationToken>())
            .Returns(false);

        var ticket = new ExternalAuthStateTicket
        {
            Protocol = "saml",
            IdentityProviderId = providerId,
            Purpose = ExternalAuthPurposes.Login,
            ReturnOrigin = "https://evil.attacker.test",
        };
        samlClient
            .ValidateAssertionAsync(
                providerId,
                Arg.Any<HttpRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(SamlAssertionResult.Failure("saml_invalid_response", ticket, TenantOrigin));

        var action = await controller.AssertionConsumerService(providerId, CancellationToken.None);

        var redirect = action.Should().BeOfTypeAndWhich<RedirectResult>().Subject;
        redirect.Url.Should().Be($"{TenantOrigin}/login?error=saml_callback_failed");
    }

    [Fact]
    public async Task Acs_HybridMfaRequired_StoresPendingTokenInCacheNeverInRedirectQuery()
    {
        var (controller, samlClient, mediator, cache, _) = CreateClientController();
        var providerId = Guid.NewGuid();
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "sub-2fa")])
        );
        var ticket = new ExternalAuthStateTicket
        {
            Protocol = "saml",
            IdentityProviderId = providerId,
            Purpose = ExternalAuthPurposes.Login,
            ReturnOrigin = PlatformOrigin,
        };
        samlClient
            .ValidateAssertionAsync(
                providerId,
                Arg.Any<HttpRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(SamlAssertionResult.Success(principal, ticket, false, null, PlatformOrigin));

        mediator
            .Send(Arg.Any<AuthenticateExternalSamlUserCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new SamlAuthResult(
                        AccessToken: string.Empty,
                        RefreshToken: string.Empty,
                        Type: "user",
                        SubscriptionStatus: null,
                        GracePhase: null,
                        EditionName: null,
                        Requires2FA: true,
                        TwoFactorPendingToken: "secret-2fa-ticket"
                    )
                )
            );

        var action = await controller.AssertionConsumerService(providerId, CancellationToken.None);

        var redirect = action.Should().BeOfTypeAndWhich<RedirectResult>().Subject;
        redirect.Url.Should().StartWith($"{PlatformOrigin}/sso/saml/callback?code=");
        redirect.Url.Should().NotContain("secret-2fa-ticket");

        await cache
            .Received(1)
            .SetAsync(
                Arg.Any<string>(),
                Arg.Is<SamlPendingLoginData>(d =>
                    d.Requires2FA
                    && d.TwoFactorPendingToken == "secret-2fa-ticket"
                    && d.AccessToken == string.Empty
                ),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            );
    }

    // ── SamlServerController (IdP side) ────────────────────────────────────

    [Fact]
    public async Task Sso_UnauthenticatedBrowserGet_RedirectsToOidcLoginPreservingQueryString()
    {
        var (controller, samlServer, mediator, _, authService) = CreateServerController(
            method: "GET",
            queryString: "?SAMLRequest=abc&RelayState=xyz"
        );
        var app = new OAuthApplication
        {
            Id = Guid.NewGuid(),
            DisplayName = "Partner SP",
            ClientId = "partner",
            Protocol = "saml",
            SamlSpEntityId = "https://sp.partner.test",
            SamlAcsUrl = "https://sp.partner.test/acs",
            IsActive = true,
        };
        samlServer.ExtractIssuerAsync(Arg.Any<HttpRequest>()).Returns(app.SamlSpEntityId);
        mediator
            .Send(Arg.Any<GetOAuthApplicationBySamlIssuerQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(app));
        samlServer
            .ProcessAuthnRequestAsync(app, Arg.Any<HttpRequest>())
            .Returns(
                Result.Success(
                    new SamlAuthnRequestContext
                    {
                        Id = "req-1",
                        Issuer = app.SamlSpEntityId,
                        RelayState = "xyz",
                    }
                )
            );
        authService
            .AuthenticateAsync(Arg.Any<HttpContext>(), "OidcSession")
            .Returns(AuthenticateResult.NoResult());

        var action = await controller.SingleSignOnService(resume: null, CancellationToken.None);

        var redirect = action.Should().BeOfTypeAndWhich<RedirectResult>().Subject;
        redirect.Url.Should().StartWith("/oidc/login?returnUrl=");
        Uri.UnescapeDataString(redirect.Url)
            .Should()
            .Contain("/api/v1/auth/saml/sso?SAMLRequest=abc&RelayState=xyz");
    }

    [Fact]
    public async Task Sso_AuthenticatedOidcSession_EmitsSignedAssertionForRegisteredSp()
    {
        var (controller, samlServer, mediator, _, authService) = CreateServerController(
            method: "GET",
            queryString: "?SAMLRequest=abc"
        );
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var app = new OAuthApplication
        {
            Id = Guid.NewGuid(),
            DisplayName = "Partner SP",
            ClientId = "partner",
            Protocol = "saml",
            TenantId = tenantId,
            SamlSpEntityId = "https://sp.partner.test",
            SamlAcsUrl = "https://sp.partner.test/acs",
            IsActive = true,
        };
        var ctx = new SamlAuthnRequestContext { Id = "req-2", Issuer = app.SamlSpEntityId };

        samlServer.ExtractIssuerAsync(Arg.Any<HttpRequest>()).Returns(app.SamlSpEntityId);
        mediator
            .Send(Arg.Any<GetOAuthApplicationBySamlIssuerQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(app));
        samlServer
            .ProcessAuthnRequestAsync(app, Arg.Any<HttpRequest>())
            .Returns(Result.Success(ctx));

        var sessionPrincipal = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim(ClaimTypes.Name, "alice"),
                    new Claim("principal_type", "user"),
                    new Claim("operational_user", "true"),
                    new Claim("tenantId", tenantId.ToString()),
                ],
                "OidcSession"
            )
        );
        authService
            .AuthenticateAsync(Arg.Any<HttpContext>(), "OidcSession")
            .Returns(
                AuthenticateResult.Success(
                    new AuthenticationTicket(sessionPrincipal, "OidcSession")
                )
            );
        controller.Request.Headers.Cookie = "scr_refresh_token=rt-valid";
        mediator
            .Send(Arg.Any<GetOidcIdentityQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new OidcIdentityDto(userId, "alice", true, tenantId)));

        mediator
            .Send(Arg.Any<GetOidcProfileClaimsQuery>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new OidcProfileDto("alice@acme.test", "Alice", "Smith", null, null, true)
                )
            );

        var expectedPost = new ContentResult
        {
            Content = "<form action=\"https://sp.partner.test/acs\"></form>",
        };
        samlServer
            .GenerateAssertionAsync(
                app,
                ctx,
                "alice@acme.test",
                Arg.Any<IDictionary<string, string>>()
            )
            .Returns(expectedPost);

        var action = await controller.SingleSignOnService(resume: null, CancellationToken.None);

        action.Should().Be(expectedPost);
    }
}
