using API.Controllers.Venue;
using API.Middleware;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using Venue.Application.Commands;
using Venue.Application.DTOs;
using Venue.Application.Services;

namespace API.UnitTests.Security;

/// <summary>
/// Regression tests verifying RFC 6749 §5.1 / OWASP ASVS V3.4 &amp; V8.1 <c>Cache-Control: no-store, no-cache</c>
/// + <c>Pragma: no-cache</c> enforcement across <c>GET</c>/<c>POST</c> auth, OIDC, OpenIddict, and guest
/// endpoints, private tenant media cache protection, and <c>GuestBookingsController</c> (<c>CK-01</c>)
/// <c>AuthCookiePolicy</c> cookie parity across production custom domains and <c>*.localhost</c> subdomains.
/// </summary>
public sealed class CacheHeadersAndGuestCookieSecurityTests
{
    private sealed class TestResponseFeature : HttpResponseFeature
    {
        private readonly List<(Func<object, Task> Callback, object State)> _onStarting = [];

        public override void OnStarting(Func<object, Task> callback, object state) =>
            _onStarting.Add((callback, state));

        public async Task FireOnStartingAsync()
        {
            for (var i = _onStarting.Count - 1; i >= 0; i--)
            {
                var (cb, state) = _onStarting[i];
                await cb(state);
            }
        }
    }

    private static (DefaultHttpContext Context, TestResponseFeature ResponseFeature) CreateContext(
        string method,
        string path
    )
    {
        var context = new DefaultHttpContext();
        var responseFeature = new TestResponseFeature();
        context.Features.Set<IHttpResponseFeature>(responseFeature);
        context.Request.Method = method;
        context.Request.Path = path;
        return (context, responseFeature);
    }

    [Theory]
    [InlineData("POST", "/api/v1/auth/admin/login", 200)]
    [InlineData("POST", "/api/v1/auth/customer-account/refresh", 200)]
    [InlineData("POST", "/api/v1/auth/admin/2fa/verify", 401)]
    [InlineData("POST", "/api/v1/admins/enc-admin-id/change-password", 200)]
    [InlineData("POST", "/connect/token", 200)]
    [InlineData("GET", "/connect/authorize", 302)]
    [InlineData("GET", "/oidc/login", 302)]
    [InlineData("POST", "/oidc/logout", 200)]
    [InlineData("POST", "/plugin-api/v1/tokens/exchange", 200)]
    [InlineData("POST", "/api/v1/venue/guest/session", 200)]
    [InlineData("GET", "/API/v1/account/security", 200)]
    public async Task CacheHeadersMiddleware_ShouldEnforceStrictNoStoreAndPragma_OnAuthOidcConnectAndGuestPaths(
        string method,
        string path,
        int statusCode
    )
    {
        var (context, responseFeature) = CreateContext(method, path);
        var middleware = new CacheHeadersMiddleware(ctx =>
        {
            ctx.Response.StatusCode = statusCode;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context);
        await responseFeature.FireOnStartingAsync();

        context.Response.Headers.CacheControl.ToString().Should().Be("no-store, no-cache");
        context.Response.Headers.Pragma.ToString().Should().Be("no-cache");
    }

    [Theory]
    [InlineData("/api/files/images/contract-scan.png")]
    [InlineData("/api/files/videos/training.mp4")]
    [InlineData("/api/files/pdfs/invoice.pdf")]
    [InlineData("/api/files/profile-images/member.webp")]
    [InlineData("/api/v1/downloads/api/files/pdfs/invoice.pdf")]
    public async Task CacheHeadersMiddleware_ShouldNeverMarkPrivateMediaOrAuthenticatedRequestsPublic(
        string path
    )
    {
        var options = new CacheHeadersOptions
        {
            Rules =
            [
                new CacheHeadersOptions.CacheRule("/api/files", 86400, AllowPublicCache: true),
                new CacheHeadersOptions.CacheRule(
                    "/api/v1/downloads",
                    3600,
                    AllowPublicCache: true
                ),
            ],
        };
        var (context, responseFeature) = CreateContext("GET", path);
        var middleware = new CacheHeadersMiddleware(_ => Task.CompletedTask, options);

        await middleware.InvokeAsync(context);
        await responseFeature.FireOnStartingAsync();

        var cacheControl = context.Response.Headers.CacheControl.ToString();
        cacheControl.Should().NotContain("public");
        cacheControl.Should().Be("no-store");

        // Authenticated or cookie-bearing requests ALWAYS clamp to `no-store, no-cache` even if a CacheRule exists
        var logoOpts = new CacheHeadersOptions
        {
            Rules =
            [
                new CacheHeadersOptions.CacheRule(
                    "/api/files/tenant-logos",
                    3600,
                    AllowPublicCache: true
                ),
            ],
        };
        var (authCtx, authFeature) = CreateContext("GET", "/api/files/tenant-logos/ahly.svg");
        authCtx.Request.Headers.Authorization = "Bearer test-jwt";
        var logoMiddleware = new CacheHeadersMiddleware(_ => Task.CompletedTask, logoOpts);

        await logoMiddleware.InvokeAsync(authCtx);
        await authFeature.FireOnStartingAsync();

        authCtx.Response.Headers.CacheControl.ToString().Should().Be("no-store, no-cache");
        authCtx.Response.Headers.Pragma.ToString().Should().Be("no-cache");

        // Downstream [ResponseCache] setting `public, max-age=60` is overridden to `no-store, no-cache` when credentials exist
        var (authedApiCtx, authedApiFeature) = CreateContext("GET", "/api/v1/reports/summary");
        authedApiCtx.Request.Headers.Authorization = "Bearer test-jwt";
        var downstreamPublicMiddleware = new CacheHeadersMiddleware(ctx =>
        {
            ctx.Response.Headers.CacheControl = "public, max-age=60";
            return Task.CompletedTask;
        });

        await downstreamPublicMiddleware.InvokeAsync(authedApiCtx);
        await authedApiFeature.FireOnStartingAsync();
        authedApiCtx.Response.Headers.CacheControl.ToString().Should().Be("no-store, no-cache");
        authedApiCtx.Response.Headers.Pragma.ToString().Should().Be("no-cache");

        // Cookie-bearing and X-API-Key requests also receive `no-store, no-cache`
        var (cookieCtx, cookieFeature) = CreateContext("GET", "/api/v1/public/stats");
        cookieCtx.Request.Headers.Cookie = "custom_session=secret-cookie";
        await downstreamPublicMiddleware.InvokeAsync(cookieCtx);
        await cookieFeature.FireOnStartingAsync();
        cookieCtx.Response.Headers.CacheControl.ToString().Should().Be("no-store, no-cache");

        var (apiKeyCtx, apiKeyFeature) = CreateContext("GET", "/api/v1/public/stats");
        apiKeyCtx.Request.Headers["X-API-Key"] = "scr_live_123";
        await downstreamPublicMiddleware.InvokeAsync(apiKeyCtx);
        await apiKeyFeature.FireOnStartingAsync();
        apiKeyCtx.Response.Headers.CacheControl.ToString().Should().Be("no-store, no-cache");

        // Unauthenticated public endpoint setting `public, max-age=60` explicitly is preserved
        var (anonPublicCtx, anonPublicFeature) = CreateContext("GET", "/api/v1/public/stats");
        await downstreamPublicMiddleware.InvokeAsync(anonPublicCtx);
        await anonPublicFeature.FireOnStartingAsync();
        anonPublicCtx.Response.Headers.CacheControl.ToString().Should().Be("public, max-age=60");
    }

    [Fact]
    public async Task GuestBookingsController_ExchangeAndLogout_ShouldUseAuthCookiePolicyForCustomDomainsAndSubdomains()
    {
        var mediator = Substitute.For<ISender>();
        var expiresAt = DateTime.UtcNow.AddMinutes(30);
        var preview = new GuestReservationResponse(
            "RES-001",
            "Ahly Arena",
            "Main Hall",
            "Court 1",
            DateTime.UtcNow,
            DateTime.UtcNow.AddHours(1),
            "UTC",
            "Confirmed",
            1,
            "Guest",
            null,
            [],
            true,
            null
        );
        mediator
            .Send(Arg.Any<ExchangeGuestSessionCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new ExchangeGuestSessionResponse("secret-guest-jwt", expiresAt, preview)
                )
            );

        var sessionSvc = new GuestSessionTokenService(Substitute.For<IIdEncryptionService>());

        // 1. Production custom domain (https://booking.club.com -> https://api.scripe.org): SameSite=None; Secure; HttpOnly
        var prodEnv = Substitute.For<IWebHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);
        var prodCtx = new DefaultHttpContext();
        prodCtx.Request.Scheme = "https";
        prodCtx.Request.Headers.Origin = "https://booking.club.com";

        var prodCtrl = new GuestBookingsController(mediator, prodEnv, sessionSvc)
        {
            ControllerContext = new ControllerContext { HttpContext = prodCtx },
        };

        var exchangeRes = await prodCtrl.ExchangeSession(
            new ExchangeGuestSessionApiRequest("raw-fragment-tok")
        );
        var okRes = exchangeRes.Should().BeOfTypeAndWhich<OkObjectResult>().Subject;
        okRes
            .Value.Should()
            .BeOfTypeAndWhich<ExchangeGuestSessionResponse>()
            .Subject.GuestSessionToken.Should()
            .BeEmpty();

        var prodSetCookie = prodCtx.Response.Headers.SetCookie.ToString().ToLowerInvariant();
        prodSetCookie.Should().Contain("scr_guest_session=secret-guest-jwt");
        prodSetCookie.Should().Contain("httponly");
        prodSetCookie.Should().Contain("secure");
        prodSetCookie.Should().Contain("samesite=none");

        // Logout clears scr_guest_session with matching SameSite=None; Secure attributes even without incoming cookie header
        var logoutCtx = new DefaultHttpContext();
        logoutCtx.Request.Scheme = "https";
        prodCtrl.ControllerContext = new ControllerContext { HttpContext = logoutCtx };
        prodCtrl.Logout().Should().BeOfType<OkObjectResult>();
        var logoutCookie = logoutCtx.Response.Headers.SetCookie.ToString().ToLowerInvariant();
        logoutCookie.Should().Contain("scr_guest_session=");
        logoutCookie.Should().Contain("samesite=none");
        logoutCookie.Should().Contain("secure");

        // 2. Development *.localhost subdomain: SameSite=None; Secure; bare HTTP localhost: SameSite=Lax
        var devEnv = Substitute.For<IWebHostEnvironment>();
        devEnv.EnvironmentName.Returns(Environments.Development);
        var subCtx = new DefaultHttpContext();
        subCtx.Request.Headers.Origin = "http://ahly.localhost:3000";
        var devCtrl = new GuestBookingsController(mediator, devEnv, sessionSvc)
        {
            ControllerContext = new ControllerContext { HttpContext = subCtx },
        };
        await devCtrl.ExchangeSession(new ExchangeGuestSessionApiRequest("raw-fragment-tok"));
        subCtx
            .Response.Headers.SetCookie.ToString()
            .ToLowerInvariant()
            .Should()
            .Contain("samesite=none");
    }
}
