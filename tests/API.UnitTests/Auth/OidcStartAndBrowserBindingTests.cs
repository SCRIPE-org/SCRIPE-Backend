using System.Security.Claims;
using System.Text.Json;
using API.Controllers;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Options;
using Identity.Application.Queries.IdentityProvider;
using Identity.Application.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace API.UnitTests.Auth;

/// <summary>
/// Regression tests verifying top-level <c>GET /api/v1/auth/oidc/start</c>,
/// <c>__Host-scripe_oidc_tx</c> cookie binding, mandatory browser-binding hashes on central OIDC and
/// SAML initiation, and atomic CSRF cookie consumption/expiration on callback errors (<c>ASVS V10.2.2</c>).
/// </summary>
public sealed class OidcStartAndBrowserBindingTests
{
    private const string PortalOrigin = "https://portal.club.com";
    private const string AuthOrigin = "https://auth.scripe.org";

    private static OidcClientController CreateOidcController(
        ISender mediator,
        HttpContext httpContext,
        IExternalAuthStateStore? stateStore = null,
        IExternalAuthHandoffStore? handoffStore = null,
        IExternalRedirectUriValidator? redirectValidator = null,
        CentralFederationOptions? federationOptions = null
    )
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["Saml:SpBaseUrl"] = "https://api.scripe.org" }
            )
            .Build();
        var opts = MsOptions.Create(
            federationOptions
                ?? new CentralFederationOptions
                {
                    Enabled = true,
                    EnableCentralOidcGetCallback = true,
                    EnableUnifiedHandoffTicket = true,
                }
        );
        var tenancy = MsOptions.Create(
            new TenancySettings
            {
                FrontendBaseUrl = "https://admin.scripe.org",
                AuthBaseUrl = AuthOrigin,
            }
        );

        return new OidcClientController(
            mediator,
            opts,
            tenancy,
            stateStore,
            handoffStore,
            redirectValidator,
            config
        )
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DiscoveryKeepsTenantAndAccountAudienceSeparate(bool adminFlow)
    {
        var tenantId = Guid.NewGuid();
        var mediator = Substitute.For<ISender>();
        IReadOnlyList<EnabledIdentityProviderDto> providers = [];
        mediator
            .Send(Arg.Any<GetEnabledIdentityProvidersQuery>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(providers));
        var controller = CreateOidcController(mediator, new DefaultHttpContext());

        var response = adminFlow
            ? await controller.GetAdminProviders(tenantId, "inherit")
            : await controller.GetCustomerAccountProviders(tenantId, "inherit");

        Assert.IsType<OkObjectResult>(response);
        await mediator
            .Received(1)
            .Send(
                new GetEnabledIdentityProvidersQuery(tenantId, adminFlow, "inherit"),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Start_ValidHttpsAndDevHttp_SetsNoStore_BindsHashes_AndIssuesExpectedTxCookie()
    {
        var mediator = Substitute.For<ISender>();
        InitiateOidcChallengeCommand? captured = null;
        mediator
            .Send(Arg.Any<InitiateOidcChallengeCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                captured = ci.ArgAt<InitiateOidcChallengeCommand>(0);
                return Result.Success(
                    new OidcChallengeResultDto("https://idp.example/auth", null, "state-1")
                );
            });

        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator.IsAllowedAsync(PortalOrigin, Arg.Any<CancellationToken>()).Returns(true);

        var httpsContext = new DefaultHttpContext();
        httpsContext.Request.Scheme = "https";
        httpsContext.Request.Host = new HostString("api.scripe.org");

        var bindingHash = ExternalAuthTokenHash.HashBase64Url(ExternalAuthTokenHash.NewToken());
        var httpsCtrl = CreateOidcController(
            mediator,
            httpsContext,
            redirectValidator: redirectValidator
        );
        var res = (
            await httpsCtrl.Start(
                "enc-idp",
                returnOrigin: PortalOrigin,
                returnPath: "/members",
                staySignedIn: true,
                browserBindingHash: bindingHash,
                ct: CancellationToken.None
            )
        )
            .Should()
            .BeOfTypeAndWhich<RedirectResult>()
            .Subject;

        res.Url.Should().Be("https://idp.example/auth");
        httpsContext.Response.Headers.CacheControl.ToString().Should().Be("no-store, no-cache");
        var setCookie = httpsContext.Response.Headers.SetCookie.ToString();
        setCookie.Should().Contain("__Host-scripe_oidc_tx=");
        setCookie.ToLowerInvariant().Should().Contain("httponly");
        setCookie.ToLowerInvariant().Should().Contain("secure");
        setCookie.ToLowerInvariant().Should().Contain("samesite=lax");
        setCookie.ToLowerInvariant().Should().Contain("path=/");
        setCookie.ToLowerInvariant().Should().Contain("max-age=600");

        var txStart =
            setCookie.IndexOf("__Host-scripe_oidc_tx=", StringComparison.Ordinal)
            + "__Host-scripe_oidc_tx=".Length;
        var txEnd = setCookie.IndexOf(';', txStart);
        var rawTxNonce = Uri.UnescapeDataString(setCookie[txStart..txEnd]);
        captured.Should().NotBeNull();
        captured!.BrowserBindingHash.Should().Be(bindingHash);
        captured.ApiTxNonceHash.Should().Be(ExternalAuthTokenHash.HashBase64Url(rawTxNonce));

        // Dev plain HTTP uses non-__Host fallback cookie without Secure attribute.
        var devEnv = Substitute.For<IHostEnvironment>();
        devEnv.EnvironmentName.Returns(Environments.Development);
        var services = new ServiceCollection().AddSingleton(devEnv).BuildServiceProvider();
        var devHttp = new DefaultHttpContext { RequestServices = services };
        devHttp.Request.Scheme = "http";
        devHttp.Request.Host = new HostString("localhost:5035");
        var devCtrl = CreateOidcController(mediator, devHttp, redirectValidator: redirectValidator);
        await devCtrl.Start("enc-idp", browserBindingHash: bindingHash, ct: CancellationToken.None);
        captured!.ReturnOrigin.Should().Be(AuthOrigin);
        var devCookie = devHttp.Response.Headers.SetCookie.ToString();
        devCookie.Should().Contain("scripe_oidc_tx=");
        devCookie.Should().NotContain("__Host-scripe_oidc_tx=");
        devCookie.ToLowerInvariant().Should().NotContain("; secure");
    }

    [Fact]
    public async Task Start_MissingOrMalformedBindingHash_RedirectsSafelyWithoutDispatchingChallenge()
    {
        var mediator = Substitute.For<ISender>();
        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator.IsAllowedAsync(PortalOrigin, Arg.Any<CancellationToken>()).Returns(true);
        var http = new DefaultHttpContext();
        http.Request.Scheme = "https";
        var ctrl = CreateOidcController(mediator, http, redirectValidator: redirectValidator);

        var missing = (
            await ctrl.Start(
                "enc-idp",
                returnOrigin: PortalOrigin,
                browserBindingHash: null,
                ct: CancellationToken.None
            )
        )
            .Should()
            .BeOfTypeAndWhich<RedirectResult>()
            .Subject;
        missing.Url.Should().Be($"{PortalOrigin}/sso/callback?error_code=sso_csrf_failed");

        var malformed = (
            await ctrl.Start(
                "enc-idp",
                returnOrigin: PortalOrigin,
                browserBindingHash: "short-invalid!",
                ct: CancellationToken.None
            )
        )
            .Should()
            .BeOfTypeAndWhich<RedirectResult>()
            .Subject;
        malformed.Url.Should().Be($"{PortalOrigin}/sso/callback?error_code=sso_csrf_failed");
        await mediator
            .DidNotReceiveWithAnyArgs()
            .Send(Arg.Any<InitiateOidcChallengeCommand>(), default);
    }

    [Fact]
    public async Task Challenge_CentralActive_RejectsMissingOrInvalidBrowserBindingHashWith422()
    {
        var mediator = Substitute.For<ISender>();
        var ctrl = CreateOidcController(mediator, new DefaultHttpContext());

        var bad = await ctrl.Challenge(
            new OidcChallengeRequest(
                "enc-idp",
                ReturnOrigin: PortalOrigin,
                BrowserBindingHash: "bad"
            ),
            CancellationToken.None
        );
        var obj = bad.Should().BeOfTypeAndWhich<ObjectResult>().Subject;
        obj.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        JsonSerializer.Serialize(obj.Value).Should().Contain("SSO_CSRF_FAILED");
        await mediator
            .DidNotReceiveWithAnyArgs()
            .Send(Arg.Any<InitiateOidcChallengeCommand>(), default);
    }

    [Fact]
    public async Task CallbackGet_BadOrMissingTxCookie_ConsumesState_ExpiresCookie_AndRedirectsCsrfFailed()
    {
        var stateStore = Substitute.For<IExternalAuthStateStore>();
        var redirectValidator = Substitute.For<IExternalRedirectUriValidator>();
        redirectValidator.IsAllowedAsync(PortalOrigin, Arg.Any<CancellationToken>()).Returns(true);

        var expectedTxHash = ExternalAuthTokenHash.HashBase64Url(ExternalAuthTokenHash.NewToken());
        stateStore
            .ConsumeAsync("st-err", Arg.Any<CancellationToken>())
            .Returns(
                new ExternalAuthStateTicket
                {
                    ReturnOrigin = PortalOrigin,
                    ApiTxNonceHash = expectedTxHash,
                }
            );

        var http1 = new DefaultHttpContext();
        http1.Request.Headers.Cookie = "__Host-scripe_oidc_tx=wrong-nonce-value";
        var ctrl1 = CreateOidcController(
            Substitute.For<ISender>(),
            http1,
            stateStore,
            redirectValidator: redirectValidator
        );
        var errRedirect = (
            await ctrl1.CallbackGet(null, "st-err", "access_denied", null, CancellationToken.None)
        )
            .Should()
            .BeOfTypeAndWhich<RedirectResult>()
            .Subject;

        errRedirect
            .Url.Should()
            .Be($"{PortalOrigin}/sso/callback?error_code=sso_csrf_failed&state=st-err");
        await stateStore.Received(1).ConsumeAsync("st-err", Arg.Any<CancellationToken>());
        http1
            .Response.Headers.SetCookie.ToString()
            .ToLowerInvariant()
            .Should()
            .Contain("max-age=0");

        // Code/state callback forwards PresentedApiTxNonce and maps SSO_CSRF_FAILED -> sso_csrf_failed.
        var mediator = Substitute.For<ISender>();
        ProcessOidcCallbackCommand? seen = null;
        mediator
            .Send(Arg.Any<ProcessOidcCallbackCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                seen = ci.ArgAt<ProcessOidcCallbackCommand>(0);
                return Result.Failure<OidcAuthResult>(
                    Error.Forbidden("SSO_CSRF_FAILED", "CSRF failed")
                );
            });
        stateStore
            .ConsumeFallbackOriginAsync("st-code", Arg.Any<CancellationToken>())
            .Returns(PortalOrigin);

        // Production / HTTPS ignores tossed fallback scripe_oidc_tx cookie when __Host-scripe_oidc_tx is absent.
        var http2 = new DefaultHttpContext();
        http2.Request.Scheme = "https";
        http2.Request.Headers.Cookie = "scripe_oidc_tx=tossed-subdomain-nonce";
        var ctrl2 = CreateOidcController(
            mediator,
            http2,
            stateStore,
            redirectValidator: redirectValidator
        );
        var csrfRedirect = (
            await ctrl2.CallbackGet("auth-c", "st-code", null, null, CancellationToken.None)
        )
            .Should()
            .BeOfTypeAndWhich<RedirectResult>()
            .Subject;

        seen!.PresentedApiTxNonce.Should().BeNull();
        csrfRedirect
            .Url.Should()
            .Be($"{PortalOrigin}/sso/callback?error_code=sso_csrf_failed&state=st-code");
        http2
            .Response.Headers.SetCookie.ToString()
            .ToLowerInvariant()
            .Should()
            .Contain("max-age=0");

        // Dev plain HTTP honors and expires scripe_oidc_tx fallback cookie.
        var devEnv = Substitute.For<IHostEnvironment>();
        devEnv.EnvironmentName.Returns(Environments.Development);
        var devHttp = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddSingleton(devEnv).BuildServiceProvider(),
        };
        devHttp.Request.Scheme = "http";
        devHttp.Request.Headers.Cookie = "scripe_oidc_tx=dev-stale-nonce";
        var devCtrl = CreateOidcController(
            mediator,
            devHttp,
            stateStore,
            redirectValidator: redirectValidator
        );
        await devCtrl.CallbackGet("auth-c", "st-code", null, null, CancellationToken.None);
        seen!.PresentedApiTxNonce.Should().Be("dev-stale-nonce");
        devHttp
            .Response.Headers.SetCookie.ToString()
            .ToLowerInvariant()
            .Should()
            .Contain("max-age=0");
    }

    [Fact]
    public async Task SamlLoginAndAcs_EnforceBrowserBindingHash_AndPropagateToLoginHandoffOnly()
    {
        var saml = Substitute.For<ISamlClientService>();
        var mediator = Substitute.For<ISender>();
        var cache = Substitute.For<ICacheService>();
        var loc = Substitute.For<ILocalizer>();
        var urls = Substitute.For<ITenantUrlResolver>();
        urls.GetPlatformUrl(Arg.Any<string>()).Returns(AuthOrigin);
        var validator = Substitute.For<IExternalRedirectUriValidator>();
        validator.IsAllowedAsync(PortalOrigin, Arg.Any<CancellationToken>()).Returns(true);
        var handoffs = Substitute.For<IExternalAuthHandoffStore>();
        ExternalAuthHandoffTicket? savedTicket = null;
        handoffs
            .CreateAsync(Arg.Any<ExternalAuthHandoffTicket>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                savedTicket = ci.ArgAt<ExternalAuthHandoffTicket>(0);
                return new IssuedHandoffHandle("hc", "hs", DateTime.UtcNow.AddMinutes(2));
            });

        var opts = MsOptions.Create(
            new CentralFederationOptions { Enabled = true, EnableUnifiedHandoffTicket = true }
        );
        var tenancy = MsOptions.Create(new TenancySettings { AuthBaseUrl = AuthOrigin });
        var ctrl = new SamlClientController(
            saml,
            mediator,
            cache,
            loc,
            urls,
            validator,
            NullLogger<SamlClientController>.Instance,
            handoffs,
            opts,
            tenancy
        )
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var pid = Guid.NewGuid();
        var denied = (
            await ctrl.Login(
                pid,
                returnOrigin: PortalOrigin,
                browserBindingHash: null,
                ct: CancellationToken.None
            )
        )
            .Should()
            .BeOfTypeAndWhich<RedirectResult>()
            .Subject;
        denied.Url.Should().Be($"{PortalOrigin}/sso/callback?error_code=sso_csrf_failed");

        var bindingHash = ExternalAuthTokenHash.HashBase64Url(ExternalAuthTokenHash.NewToken());
        saml.CreateLoginRequestUrlWithContextAsync(
                pid,
                null,
                Arg.Any<ExternalLoginInitiationContext>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success("https://idp.example/saml"));
        var started = (
            await ctrl.Login(
                pid,
                returnOrigin: PortalOrigin,
                browserBindingHash: bindingHash,
                ct: CancellationToken.None
            )
        )
            .Should()
            .BeOfTypeAndWhich<RedirectResult>()
            .Subject;
        started.Url.Should().Be("https://idp.example/saml");
        await saml.Received(1)
            .CreateLoginRequestUrlWithContextAsync(
                pid,
                null,
                Arg.Is<ExternalLoginInitiationContext>(c => c.BrowserBindingHash == bindingHash),
                Arg.Any<CancellationToken>()
            );

        // ACS forwards ticket.BrowserBindingHash to AuthenticateExternalSamlUserCommand and stores it on handoff ticket.
        var claims = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "saml-sub")], "saml")
        );
        saml.ValidateAssertionAsync(pid, Arg.Any<HttpRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                SamlAssertionResult.Success(
                    claims,
                    new ExternalAuthStateTicket
                    {
                        Purpose = ExternalAuthPurposes.Login,
                        ReturnOrigin = PortalOrigin,
                        BrowserBindingHash = bindingHash,
                    },
                    false,
                    null,
                    PortalOrigin
                )
            );
        mediator
            .Send(
                Arg.Is<AuthenticateExternalSamlUserCommand>(c =>
                    c.BrowserBindingHash == bindingHash
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new SamlAuthResult(
                        "jwt",
                        "rt",
                        "user",
                        null,
                        null,
                        null,
                        false,
                        BrowserBindingHash: bindingHash
                    )
                )
            );

        await ctrl.AssertionConsumerService(pid, CancellationToken.None);
        savedTicket.Should().NotBeNull();
        savedTicket!.BrowserBindingHash.Should().Be(bindingHash);
    }
}
