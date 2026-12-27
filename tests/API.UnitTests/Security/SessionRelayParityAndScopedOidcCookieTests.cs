using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using API.Controllers;
using API.Middleware;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Settings;
using Core.Infrastructure.Services;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.QrLogin;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace API.UnitTests.Security;

/// <summary>
/// Unit tests verifying:
/// 1) Scoped <c>scr.oidc.session</c> cookie preservation on <c>/api/v1/auth/{user,user}/2fa/verify</c>
///    strictly for federated SSO pending-ticket flows (<c>IsExternalSsoFlow = true</c>).
/// 2) <see cref="QrLoginController.CheckStatus"/> HMAC session relay header emission with zero
///    <c>Set-Cookie</c> headers and fail-closed rejection before consuming single-use QR sessions.
/// 3) <see cref="CookieAuthMiddleware"/> custom-domain S2S relay parity across establish/rotate routes.
/// </summary>
public sealed class SessionRelayParityAndScopedOidcCookieTests
{
    private const string ValidSecret = "unit-test-relay-hmac-secret-minimum-32-chars!!";
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 24, 15, 0, 0, TimeSpan.Zero);

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => FixedNow;
    }

    private static SessionRelayAuthenticator CreateAuthenticator(
        CentralFederationOptions? federation = null
    )
    {
        var cache = new MemoryCacheService(
            new MemoryCache(new MemoryCacheOptions()),
            NullLogger<MemoryCacheService>.Instance
        );
        var opts = MsOptions.Create(
            federation
                ?? new CentralFederationOptions
                {
                    Enabled = true,
                    EnableCustomDomainFirstPartySessionRelay = true,
                    SessionRelayHmacSecret = ValidSecret,
                }
        );
        return new SessionRelayAuthenticator(
            opts,
            NullLogger<SessionRelayAuthenticator>.Instance,
            cache,
            timeProvider: new FixedTimeProvider()
        );
    }

    private static DefaultHttpContext CreateSignedContext(
        string method,
        string path,
        string bodyJson,
        string nonce,
        string secret = ValidSecret
    )
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(bodyJson));
        context.Response.Body = new MemoryStream();

        var ts = FixedNow.ToUnixTimeSeconds().ToString();
        var bodySha = Convert
            .ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(bodyJson)))
            .ToLowerInvariant();
        var canonical =
            $"{method.ToUpperInvariant()}\n{path}\n{bodySha}\n{nonce}\n{ts}\n203.0.113.10";
        var sig = Convert
            .ToHexString(
                HMACSHA256.HashData(
                    Encoding.UTF8.GetBytes(secret),
                    Encoding.UTF8.GetBytes(canonical)
                )
            )
            .ToLowerInvariant();

        context.Request.Headers[SessionRelayAuthenticator.TimestampHeader] = ts;
        context.Request.Headers[SessionRelayAuthenticator.NonceHeader] = nonce;
        context.Request.Headers[SessionRelayAuthenticator.ClientIpHeader] = "203.0.113.10";
        context.Request.Headers[SessionRelayAuthenticator.SignatureHeader] = sig;
        return context;
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task TwoFactorVerify_ClearsOidcSessionOnNativeOrMagicLink_AndPreservesStrictlyOnFederatedSso(
        bool isOperationalUserEndpoint,
        bool isExternalSsoFlow
    )
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns("Production");
        var branding = MsOptions.Create(new BrandingSettings());
        var mediator = Substitute.For<ISender>();
        var path = isOperationalUserEndpoint
            ? "/api/v1/auth/user/2fa/verify"
            : "/api/v1/auth/customer-account/2fa/verify";

        var middleware = new CookieAuthMiddleware(
            async ctx =>
            {
                IActionResult actionResult;
                if (isOperationalUserEndpoint)
                {
                    mediator
                        .Send(Arg.Any<Verify2FACommand>(), Arg.Any<CancellationToken>())
                        .Returns(
                            Result.Success(
                                new Verify2FAResult(
                                    "jwt-a",
                                    "rt-a",
                                    DateTime.UtcNow.AddMinutes(15),
                                    StaySignedIn: true,
                                    IsExternalSsoFlow: isExternalSsoFlow
                                )
                            )
                        );
                    var ctrl = new UserAuthController(mediator, branding)
                    {
                        ControllerContext = new ControllerContext { HttpContext = ctx },
                    };
                    actionResult = await ctrl.Verify2FA(
                        new Verify2FARequest("user", "pw", "123456")
                    );
                }
                else
                {
                    mediator
                        .Send(
                            Arg.Any<VerifyCustomerAccount2FACommand>(),
                            Arg.Any<CancellationToken>()
                        )
                        .Returns(
                            Result.Success(
                                new TokenResponse(
                                    "jwt-u",
                                    "rt-u",
                                    DateTime.UtcNow.AddMinutes(15),
                                    StaySignedIn: true,
                                    IsExternalSsoFlow: isExternalSsoFlow
                                )
                            )
                        );
                    var ctrl = new CustomerAccountAuthController(mediator, branding)
                    {
                        ControllerContext = new ControllerContext { HttpContext = ctx },
                    };
                    actionResult = await ctrl.Verify2FA(
                        new Verify2FARequest("user", "pw", "123456")
                    );
                }

                var ok = (ObjectResult)actionResult;
                ctx.Response.StatusCode = ok.StatusCode ?? StatusCodes.Status200OK;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync(
                    JsonSerializer.Serialize(
                        ok.Value,
                        new JsonSerializerOptions(JsonSerializerDefaults.Web)
                    )
                );
            },
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            MsOptions.Create(new CookieAuthOptions()),
            branding
        );

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Method = HttpMethods.Post;
        httpContext.Request.Path = path;
        httpContext.Request.Body = new MemoryStream("{}"u8.ToArray());
        httpContext.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(httpContext);

        httpContext
            .Items.ContainsKey("Scripe.Auth.PreserveOidcSession")
            .Should()
            .Be(isExternalSsoFlow);
        var setCookies = httpContext.Response.Headers.SetCookie.ToArray();
        var rtPrefix = $"{branding.Value.RefreshTokenCookie}=";
        var oidcPrefix = $"{branding.Value.OidcSessionCookie}=";
        setCookies.Any(c => c!.StartsWith(rtPrefix, StringComparison.Ordinal)).Should().BeTrue();
        var deletesOidc = setCookies.Any(c =>
            c!.StartsWith($"{oidcPrefix};", StringComparison.Ordinal)
            || (
                c.StartsWith(oidcPrefix, StringComparison.Ordinal)
                && c.Contains("1970", StringComparison.Ordinal)
            )
        );
        deletesOidc.Should().Be(!isExternalSsoFlow);

        httpContext.Response.Body.Position = 0;
        var body = await new StreamReader(httpContext.Response.Body).ReadToEndAsync();
        body.ToLowerInvariant().Should().NotContain("refreshtoken");
        body.ToLowerInvariant().Should().NotContain("isexternalssoflow");
    }

    [Fact]
    public async Task QrLoginController_CheckStatus_RelayHmac_EmitsHeadersWithoutCookies_AndRejectsTamperBeforeConsuming()
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns("Production");
        var branding = MsOptions.Create(new BrandingSettings());
        var cookieOpts = MsOptions.Create(
            new CookieAuthOptions { CookieMaxAge = TimeSpan.FromDays(7) }
        );
        var auth = CreateAuthenticator();
        var mediator = Substitute.For<ISender>();
        const string path = "/api/v1/auth/qr-login/session/qr-123/status";

        // 1. Forged signature MUST fail closed 401 BEFORE calling _mediator.Send (preserving single-use QR session)
        var forgedCtx = CreateSignedContext(
            HttpMethods.Get,
            path,
            string.Empty,
            "nonce-qr-forged-0001",
            "wrong-secret-012345678901234567890123456"
        );
        var ctrlForged = new QrLoginController(mediator, env, branding, auth, cookieOpts)
        {
            ControllerContext = new ControllerContext { HttpContext = forgedCtx },
        };
        var forgedRes = (ObjectResult)
            await ctrlForged.CheckStatus("qr-123", CancellationToken.None);
        forgedRes.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        await mediator
            .DidNotReceive()
            .Send(Arg.Any<CheckQrSessionStatusCommand>(), Arg.Any<CancellationToken>());

        // 2. Approved relay poll emits X-Scripe-Relay-Refresh-* headers and ZERO Set-Cookie headers
        mediator
            .Send(Arg.Any<CheckQrSessionStatusCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new QrSessionStatusResponse(
                        "approved",
                        "qr-jwt",
                        DateTime.UtcNow.AddMinutes(15),
                        "User",
                        null,
                        "/dashboard",
                        RefreshToken: "qr-rt-1",
                        StaySignedIn: true
                    )
                )
            );
        var validCtx = CreateSignedContext(
            HttpMethods.Get,
            path,
            string.Empty,
            "nonce-qr-approved-0002"
        );
        var jwt = Substitute.For<Identity.Application.Abstractions.IJwtService>();
        jwt.GetRelayResponsePrincipalType("qr-jwt").Returns("user");
        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(Identity.Application.Abstractions.IJwtService)).Returns(jwt);
        validCtx.RequestServices = services;
        var ctrlValid = new QrLoginController(mediator, env, branding, auth, cookieOpts)
        {
            ControllerContext = new ControllerContext { HttpContext = validCtx },
        };
        var okRes = await ctrlValid.CheckStatus("qr-123", CancellationToken.None);
        okRes.Should().BeOfType<OkObjectResult>();
        validCtx
            .Response.Headers[SessionRelayAuthenticator.ResponsePrincipalTypeHeader]
            .ToString()
            .Should()
            .Be("user");
        validCtx
            .Response.Headers[SessionRelayAuthenticator.ResponseRefreshTokenHeader]
            .ToString()
            .Should()
            .Be("qr-rt-1");
        validCtx
            .Response.Headers[SessionRelayAuthenticator.ResponseRefreshMaxAgeHeader]
            .ToString()
            .Should()
            .Be("604800");
        validCtx.Response.Headers.SetCookie.Count.Should().Be(0);
        validCtx.Response.Headers.CacheControl.ToString().Should().Be("no-store");

        var mismatch = CreateSignedContext(
            HttpMethods.Get,
            path,
            string.Empty,
            "nonce-qr-mismatch-0004"
        );
        jwt.GetRelayResponsePrincipalType("qr-jwt").Returns("customer_account");
        mismatch.RequestServices = services;
        ctrlValid.ControllerContext = new ControllerContext { HttpContext = mismatch };
        var refused = await ctrlValid.CheckStatus("qr-123", CancellationToken.None);
        ((ObjectResult)refused).StatusCode.Should().Be(StatusCodes.Status502BadGateway);
        mismatch
            .Response.Headers.ContainsKey(SessionRelayAuthenticator.ResponseRefreshTokenHeader)
            .Should()
            .BeFalse();
        mismatch
            .Response.Headers.ContainsKey(SessionRelayAuthenticator.ResponsePrincipalTypeHeader)
            .Should()
            .BeFalse();

        // 3. Pending relay poll emits 200 OK with zero Set-Cookie and zero relay refresh headers
        mediator
            .Send(Arg.Any<CheckQrSessionStatusCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(new QrSessionStatusResponse("pending", null, null, null, null, null))
            );
        var pendingCtx = CreateSignedContext(
            HttpMethods.Get,
            path,
            string.Empty,
            "nonce-qr-pending-0003"
        );
        var ctrlPending = new QrLoginController(mediator, env, branding, auth, cookieOpts)
        {
            ControllerContext = new ControllerContext { HttpContext = pendingCtx },
        };
        (await ctrlPending.CheckStatus("qr-123", CancellationToken.None))
            .Should()
            .BeOfType<OkObjectResult>();
        pendingCtx
            .Response.Headers.ContainsKey(SessionRelayAuthenticator.ResponseRefreshTokenHeader)
            .Should()
            .BeFalse();
        pendingCtx.Response.Headers.SetCookie.Count.Should().Be(0);
    }

    [Theory]
    [InlineData("/api/v1/auth/user/login", "nonce-relay-route-0001", false)]
    [InlineData("/api/v1/auth/magic-link/verify", "nonce-relay-route-0002", true)]
    [InlineData("/api/v1/auth/phone-otp/verify", "nonce-relay-route-0003", true)]
    [InlineData("/api/v1/auth/passkeys/authentication/verify", "nonce-relay-route-0004", false)]
    [InlineData("/api/v1/auth/oidc/complete-workspace-selection", "nonce-relay-route-0005", true)]
    [InlineData("/api/v1/auth/user/force-change-password", "nonce-relay-route-0006", false)]
    [InlineData("/api/v1/users/enc-user-1/change-password", "nonce-relay-route-0007", true)]
    [InlineData("/api/v1/auth/user/impersonate/enc-target-1", "nonce-relay-route-0008", false)]
    [InlineData("/api/v1/auth/user/stop-impersonation", "nonce-relay-route-0009", true)]
    [InlineData("/api/v1/auth/signup/complete-session", "nonce-relay-route-0010", true)]
    [InlineData("/api/v1/auth/user/2fa/verify", "nonce-relay-route-0011", true, "user")]
    [InlineData(
        "/api/v1/auth/customer-account/2fa/verify",
        "nonce-relay-route-0012",
        false,
        "customer_account"
    )]
    public async Task CookieAuthMiddleware_CustomDomainRelayParity_EmitsHeadersStripsBodyAndSetsZeroCookies(
        string path,
        string nonce,
        bool staySignedIn,
        string expectedFamily = "user"
    )
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns("Production");
        var auth = CreateAuthenticator();
        var middleware = new CookieAuthMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync(
                    $$$"""{"accessToken":"jwt-ok","refreshToken":"rt-rotated","staySignedIn":{{{(staySignedIn ? "true" : "false")}}}}"""
                );
            },
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            MsOptions.Create(new CookieAuthOptions { CookieMaxAge = TimeSpan.FromDays(7) }),
            MsOptions.Create(new BrandingSettings()),
            auth
        );

        var ctx = CreateSignedContext(
            HttpMethods.Post,
            path,
            """{"refreshToken":"incoming-rt"}""",
            nonce
        );
        var jwt = Substitute.For<Identity.Application.Abstractions.IJwtService>();
        jwt.GetRelayResponsePrincipalType("jwt-ok").Returns(expectedFamily);
        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(Identity.Application.Abstractions.IJwtService)).Returns(jwt);
        ctx.RequestServices = services;
        await middleware.InvokeAsync(ctx);
        ctx.Response.Headers[SessionRelayAuthenticator.ResponsePrincipalTypeHeader]
            .ToString()
            .Should()
            .Be(expectedFamily);

        ctx.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        ctx.Response.Headers[SessionRelayAuthenticator.ResponseRefreshTokenHeader]
            .ToString()
            .Should()
            .Be("rt-rotated");
        ctx.Response.Headers[SessionRelayAuthenticator.ResponseRefreshMaxAgeHeader]
            .ToString()
            .Should()
            .Be(staySignedIn ? "604800" : "0");
        ctx.Response.Headers.SetCookie.Count.Should().Be(0);
        ctx.Response.Body.Position = 0;
        var json = await new StreamReader(ctx.Response.Body).ReadToEndAsync();
        json.ToLowerInvariant().Should().NotContain("refreshtoken");
        json.ToLowerInvariant().Should().NotContain("staysignedin");
    }

    [Fact]
    public async Task CookieAuthMiddleware_RevokeAllSessionsRelay_PreservesBodyRefreshTokenAndSetsZeroCookies()
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns("Production");
        string? downstreamBody = null;
        var middleware = new CookieAuthMiddleware(
            async ctx =>
            {
                downstreamBody = await new StreamReader(ctx.Request.Body).ReadToEndAsync();
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                await ctx.Response.WriteAsync("""{"revokedCount":3}""");
            },
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            MsOptions.Create(new CookieAuthOptions()),
            MsOptions.Create(new BrandingSettings()),
            CreateAuthenticator()
        );

        var ctx = CreateSignedContext(
            HttpMethods.Post,
            "/api/v1/auth/user/sessions/revoke-all",
            """{"refreshToken":"current-rt"}""",
            "nonce-revoke-all-0001"
        );
        await middleware.InvokeAsync(ctx);

        ctx.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        downstreamBody.Should().Contain("current-rt");
        ctx.Response.Headers.SetCookie.Count.Should().Be(0);
    }
}
