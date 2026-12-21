using System.Reflection;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using API.Controllers;
using API.Middleware;
using API.Security;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Settings;
using Identity.Application.Options;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace API.UnitTests.Security;

/// <summary>
/// Unit tests verifying ephemeral session-relay cookie max-age, OIDC session preservation on MFA
/// and password rotation, cookie-consuming CSRF hardening, OIDC GET logout protection, and
/// <c>MustChangePasswordMiddleware</c> Sudo step-up exemptions.
/// </summary>
public sealed class AuthCsrfRelayAndRateLimitHardeningTests
{
    [Fact]
    public async Task CookieAuthMiddleware_EmitsZeroRelayMaxAge_AndPreservesOidcSessionOnMfaAndPasswordRotation()
    {
        const string relaySecret = "unit-test-relay-hmac-secret-with-at-least-32-chars";
        var fedOpts = MsOptions.Create(
            new CentralFederationOptions
            {
                Enabled = true,
                EnableCustomDomainFirstPartySessionRelay = true,
                SessionRelayHmacSecret = relaySecret,
            }
        );
        var relayCache = Substitute.For<ICacheService>();
        relayCache
            .TryAddAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var relayAuth = new SessionRelayAuthenticator(
            fedOpts,
            NullLogger<SessionRelayAuthenticator>.Instance,
            relayCache
        );
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Development);
        var mw = new CookieAuthMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = 200;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync(
                    JsonSerializer.Serialize(
                        new
                        {
                            accessToken = "jwt-1",
                            refreshToken = "rt-1",
                            staySignedIn = false,
                        }
                    ),
                    Encoding.UTF8
                );
            },
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            MsOptions.Create(new CookieAuthOptions()),
            MsOptions.Create(new BrandingSettings()),
            relayAuth,
            fedOpts
        );

        var relayCtx = new DefaultHttpContext();
        relayCtx.Request.Method = HttpMethods.Post;
        relayCtx.Request.Path = "/api/v1/auth/admin/login";
        relayCtx.Request.Body = new MemoryStream(Array.Empty<byte>());
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var nonce = Guid.NewGuid().ToString("N");
        var clientIp = "203.0.113.10";
        var bodySha = Convert.ToHexString(SHA256.HashData(Array.Empty<byte>())).ToLowerInvariant();
        var canonical = $"POST\n/api/v1/auth/admin/login\n{bodySha}\n{nonce}\n{ts}\n{clientIp}";
        var sig = Convert
            .ToHexString(
                HMACSHA256.HashData(
                    Encoding.UTF8.GetBytes(relaySecret),
                    Encoding.UTF8.GetBytes(canonical)
                )
            )
            .ToLowerInvariant();
        relayCtx.Request.Headers[SessionRelayAuthenticator.TimestampHeader] = ts;
        relayCtx.Request.Headers[SessionRelayAuthenticator.NonceHeader] = nonce;
        relayCtx.Request.Headers[SessionRelayAuthenticator.ClientIpHeader] = clientIp;
        relayCtx.Request.Headers[SessionRelayAuthenticator.SignatureHeader] = sig;
        relayCtx.Response.Body = new MemoryStream();
        var jwt = Substitute.For<Identity.Application.Abstractions.IJwtService>();
        jwt.GetRelayResponsePrincipalType("jwt-1").Returns("admin");
        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(Identity.Application.Abstractions.IJwtService)).Returns(jwt);
        relayCtx.RequestServices = services;
        await mw.InvokeAsync(relayCtx);
        relayCtx
            .Response.Headers[SessionRelayAuthenticator.ResponsePrincipalTypeHeader]
            .ToString()
            .Should()
            .Be("admin");
        relayCtx
            .Response.Headers[SessionRelayAuthenticator.ResponseRefreshTokenHeader]
            .ToString()
            .Should()
            .Be("rt-1");
        relayCtx
            .Response.Headers[SessionRelayAuthenticator.ResponseRefreshMaxAgeHeader]
            .ToString()
            .Should()
            .Be("0");

        foreach (
            var preservedPath in new[]
            {
                "/api/v1/auth/admin/2fa/verify",
                "/api/v1/auth/admin/change-password",
                "/api/v1/auth/admin/force-change-password",
            }
        )
        {
            var ctx = new DefaultHttpContext();
            ctx.Request.Method = HttpMethods.Post;
            ctx.Request.Path = preservedPath;
            ctx.Response.Body = new MemoryStream();
            await mw.InvokeAsync(ctx);
            ctx.Response.Headers.SetCookie.ToString()
                .Should()
                .NotContain("scr.oidc.session=", $"{preservedPath} must keep scr.oidc.session");
        }
    }

    [Fact]
    public async Task CsrfMiddleware_ValidatesOriginAlways_AndProtectsAnonymousCookieConsumingAuthRoutes()
    {
        var nextCount = 0;
        var mw = new CsrfMiddleware(
            _ =>
            {
                nextCount++;
                return Task.CompletedTask;
            },
            NullLogger<CsrfMiddleware>.Instance,
            new CsrfOptions
            {
                HmacSecret = new string('s', 40),
                TrustedOrigins = ["https://admin.scripe.org"],
            }
        );

        var untrustedNoFetch = new DefaultHttpContext();
        untrustedNoFetch.Request.Method = HttpMethods.Post;
        untrustedNoFetch.Request.Path = "/api/v1/auth/admin/login";
        untrustedNoFetch.Request.Headers.Origin = "https://evil.scripe.org";
        await mw.InvokeAsync(untrustedNoFetch);
        untrustedNoFetch.Response.StatusCode.Should().Be(403);

        var cookieRefreshNoProof = new DefaultHttpContext();
        cookieRefreshNoProof.Request.Method = HttpMethods.Post;
        cookieRefreshNoProof.Request.Path = "/api/v1/auth/admin/refresh";
        cookieRefreshNoProof.Request.Headers.Cookie = "scr_refresh_token=rt-1";
        await mw.InvokeAsync(cookieRefreshNoProof);
        cookieRefreshNoProof.Response.StatusCode.Should().Be(403);

        var cookieRefreshTrustedOrigin = new DefaultHttpContext();
        cookieRefreshTrustedOrigin.Request.Method = HttpMethods.Post;
        cookieRefreshTrustedOrigin.Request.Path = "/api/v1/auth/admin/refresh";
        cookieRefreshTrustedOrigin.Request.Headers.Cookie = "scr_refresh_token=rt-1";
        cookieRefreshTrustedOrigin.Request.Headers.Origin = "https://admin.scripe.org";
        await mw.InvokeAsync(cookieRefreshTrustedOrigin);
        cookieRefreshTrustedOrigin.Response.StatusCode.Should().Be(200);
        nextCount.Should().Be(1);

        var relayRefresh = new DefaultHttpContext();
        relayRefresh.Request.Method = HttpMethods.Post;
        relayRefresh.Request.Path = "/api/v1/auth/admin/logout";
        relayRefresh.Request.Headers.Cookie = "scr_refresh_token=rt-1";
        relayRefresh.Items[SessionRelayAuthenticator.AuthenticatedContextKey] = true;
        await mw.InvokeAsync(relayRefresh);
        relayRefresh.Response.StatusCode.Should().Be(200);
        nextCount.Should().Be(2);
    }

    [Fact]
    public async Task OidcLoginController_Logout_BlocksSubresourceAndUntrustedCrossSiteGet_AllowsSafeNavigate()
    {
        var logoutMethod = typeof(OidcLoginController).GetMethod(
            nameof(OidcLoginController.Logout)
        );
        logoutMethod!.GetCustomAttribute<HttpPostAttribute>().Should().NotBeNull();

        var authService = Substitute.For<IAuthenticationService>();
        var services = new ServiceCollection().AddSingleton(authService).BuildServiceProvider();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Cors:AllowedOrigins:0"] = "https://admin.scripe.org",
                }
            )
            .Build();
        var urlHelper = Substitute.For<IUrlHelper>();
        urlHelper.IsLocalUrl("/signed-out").Returns(true);

        OidcLoginController CreateController(string method, Action<HttpRequest> configure)
        {
            var ctx = new DefaultHttpContext { RequestServices = services };
            ctx.Request.Method = method;
            ctx.Request.Scheme = "https";
            ctx.Request.Host = new HostString("api.scripe.org");
            configure(ctx.Request);
            return new OidcLoginController(Substitute.For<ISender>(), config)
            {
                ControllerContext = new ControllerContext { HttpContext = ctx },
                Url = urlHelper,
            };
        }

        var imgGet = await CreateController(
                HttpMethods.Get,
                r => r.Headers["Sec-Fetch-Dest"] = "image"
            )
            .Logout("/signed-out");
        imgGet.Should().BeOfTypeAndWhich<ObjectResult>().Subject.StatusCode.Should().Be(403);

        var crossUntrusted = await CreateController(
                HttpMethods.Get,
                r =>
                {
                    r.Headers["Sec-Fetch-Site"] = "cross-site";
                    r.Headers["Sec-Fetch-Mode"] = "navigate";
                    r.Headers["Sec-Fetch-Dest"] = "document";
                    r.Headers.Origin = "https://evil.example";
                }
            )
            .Logout("/signed-out");
        crossUntrusted
            .Should()
            .BeOfTypeAndWhich<ObjectResult>()
            .Subject.StatusCode.Should()
            .Be(403);

        var safeNav = await CreateController(
                HttpMethods.Get,
                r =>
                {
                    r.Headers["Sec-Fetch-Site"] = "same-site";
                    r.Headers["Sec-Fetch-Mode"] = "navigate";
                    r.Headers["Sec-Fetch-Dest"] = "document";
                }
            )
            .Logout("/signed-out");
        safeNav.Should().BeOfTypeAndWhich<RedirectResult>().Subject.Url.Should().Be("/signed-out");
        await authService.Received(1).SignOutAsync(Arg.Any<HttpContext>(), "OidcSession", null);
    }

    [Theory]
    [InlineData("GET", "/api/v1/auth/sudo/status")]
    [InlineData("POST", "/api/v1/auth/sudo/verify")]
    [InlineData("POST", "/api/v1/auth/passkeys/sudo/begin")]
    [InlineData("POST", "/api/v1/auth/passkeys/sudo-verify")]
    public async Task MustChangePasswordMiddleware_WithMcpTrue_AllowsSudoStepUpEndpoints(
        string method,
        string path
    )
    {
        var nextCalled = false;
        var mw = new MustChangePasswordMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        var ctx = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("mcp", "true")], "jwt")),
        };
        ctx.Request.Method = method;
        ctx.Request.Path = path;
        await mw.InvokeAsync(ctx);
        nextCalled.Should().BeTrue();
    }
}
