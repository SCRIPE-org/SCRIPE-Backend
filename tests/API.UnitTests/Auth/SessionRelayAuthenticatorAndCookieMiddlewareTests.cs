using System.Security.Cryptography;
using System.Text;
using API.Middleware;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Settings;
using Core.Infrastructure.Services;
using Identity.Application.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using MsOptions = Microsoft.Extensions.Options.Options;
using TestCommon.Authorization;

namespace API.UnitTests.Auth;

/// <summary>
/// Unit tests for <see cref="SessionRelayAuthenticator"/> and <see cref="CookieAuthMiddleware"/>
/// session-relay response emission, replay protection, skew limits, fail-closed secret guards,
/// JSON stripping, and zero CORS header exposure (<c>SEC-RELAY-01</c>).
/// </summary>
public sealed class SessionRelayAuthenticatorAndCookieMiddlewareTests
{
    private const string ValidSecret = "unit-test-relay-hmac-secret-minimum-32-chars!!";

    private sealed class MutableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Current { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Current;
    }

    private static (
        SessionRelayAuthenticator Auth,
        ICacheService Cache,
        MutableTimeProvider Clock
    ) CreateAuthenticator(CentralFederationOptions? federation = null)
    {
        var cache = new MemoryCacheService(
            new MemoryCache(new MemoryCacheOptions()),
            NullLogger<MemoryCacheService>.Instance
        );
        var clock = new MutableTimeProvider(
            new DateTimeOffset(2026, 11, 23, 18, 0, 0, TimeSpan.Zero)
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
        var auth = new SessionRelayAuthenticator(
            opts,
            NullLogger<SessionRelayAuthenticator>.Instance,
            cache,
            timeProvider: clock
        );
        return (auth, cache, clock);
    }

    private static DefaultHttpContext CreateSignedRequest(
        string method,
        string path,
        string bodyJson,
        DateTimeOffset now,
        string nonce = "0123456789abcdef0123456789abcdef",
        string clientIp = "203.0.113.9",
        string secret = ValidSecret
    )
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(bodyJson));
        context.Response.Body = new MemoryStream();

        var ts = now.ToUnixTimeSeconds().ToString();
        var bodySha256 = Convert
            .ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(bodyJson)))
            .ToLowerInvariant();
        var canonical =
            $"{method.ToUpperInvariant()}\n{path}\n{bodySha256}\n{nonce}\n{ts}\n{clientIp}";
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
        context.Request.Headers[SessionRelayAuthenticator.ClientIpHeader] = clientIp;
        context.Request.Headers[SessionRelayAuthenticator.SignatureHeader] = sig;
        return context;
    }

    [Fact]
    public async Task CookieAuthMiddleware_HandoffRelay_EmitsRelayHeaders_StripsJson_AndPreservesOnNonRelay()
    {
        var (auth, _, clock) = CreateAuthenticator();
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns("Production");
        var branding = new BrandingSettings();

        var middleware = new CookieAuthMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync(
                    """{"purpose":"login","type":"user","accessToken":"jwt-1","refreshToken":"rt-secret","staySignedIn":true}""",
                    Encoding.UTF8
                );
            },
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            MsOptions.Create(new CookieAuthOptions { CookieMaxAge = TimeSpan.FromDays(7) }),
            MsOptions.Create(branding),
            auth
        );

        var relayCtx = CreateSignedRequest(
            "POST",
            "/api/v1/auth/sso/handoff",
            """{"code":"c1","state":"s1"}""",
            clock.Current
        );
        var jwt = Substitute.For<Identity.Application.Abstractions.IJwtService>();
        jwt.GetRelayResponsePrincipalType("jwt-1").Returns("user");
        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(Identity.Application.Abstractions.IJwtService)).Returns(jwt);
        relayCtx.RequestServices = services;
        await middleware.InvokeAsync(relayCtx);
        relayCtx
            .Response.Headers[SessionRelayAuthenticator.ResponsePrincipalTypeHeader]
            .ToString()
            .Should()
            .Be("user");

        relayCtx.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        relayCtx
            .Response.Headers[SessionRelayAuthenticator.ResponseRefreshTokenHeader]
            .ToString()
            .Should()
            .Be("rt-secret");
        relayCtx
            .Response.Headers[SessionRelayAuthenticator.ResponseRefreshMaxAgeHeader]
            .ToString()
            .Should()
            .Be("604800");
        relayCtx
            .Response.Headers.AccessControlExposeHeaders.ToString()
            .Should()
            .NotContain("X-Scripe-Relay-Refresh");

        relayCtx.Response.Body.Position = 0;
        var jsonOut = await new StreamReader(relayCtx.Response.Body).ReadToEndAsync();
        jsonOut.Should().Contain("\"accessToken\":\"jwt-1\"");
        jsonOut.Should().NotContain("refreshToken");
        jsonOut.Should().NotContain("rt-secret");
        jsonOut.Should().NotContain("staySignedIn");

        // Non-relay request MUST NOT emit relay headers, moves refreshToken into httpOnly cookie and strips JSON
        var directCtx = new DefaultHttpContext();
        directCtx.Request.Method = "POST";
        directCtx.Request.Path = "/api/v1/auth/sso/handoff";
        directCtx.Request.Body = new MemoryStream(
            Encoding.UTF8.GetBytes("""{"code":"c2","state":"s2"}""")
        );
        directCtx.Response.Body = new MemoryStream();
        await middleware.InvokeAsync(directCtx);

        directCtx
            .Response.Headers.ContainsKey(SessionRelayAuthenticator.ResponseRefreshTokenHeader)
            .Should()
            .BeFalse();
        directCtx
            .Response.Headers.SetCookie.ToString()
            .Should()
            .Contain($"{branding.RefreshTokenCookie}=rt-secret");
        directCtx.Response.Body.Position = 0;
        var directJson = await new StreamReader(directCtx.Response.Body).ReadToEndAsync();
        directJson.Should().NotContain("rt-secret");
    }

    [Fact]
    public async Task SessionRelayAuthenticator_RejectsReplay_ExpiredTs_TamperedBody_MissingHeader_AndWeakSecret()
    {
        var (auth, _, clock) = CreateAuthenticator();

        // 1. Valid first use passes; replay fails with 401
        var first = CreateSignedRequest(
            "POST",
            "/api/v1/auth/user/refresh",
            """{"refreshToken":"rt-1"}""",
            clock.Current,
            nonce: "nonce-unique-1111111111"
        );
        (await auth.AuthenticateAsync(first)).IsAuthenticated.Should().BeTrue();

        var replay = CreateSignedRequest(
            "POST",
            "/api/v1/auth/user/refresh",
            """{"refreshToken":"rt-1"}""",
            clock.Current,
            nonce: "nonce-unique-1111111111"
        );
        var replayOutcome = await auth.AuthenticateAsync(replay);
        replayOutcome.IsAuthenticated.Should().BeFalse();
        replayOutcome.FailureStatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        replayOutcome.ErrorCode.Should().Be("SESSION_RELAY_REPLAYED");

        // 2. Expired ts (> 30s skew) rejected
        var expired = CreateSignedRequest(
            "POST",
            "/api/v1/auth/user/refresh",
            "{}",
            clock.Current.AddSeconds(-35),
            nonce: "nonce-unique-2222222222"
        );
        var expiredOutcome = await auth.AuthenticateAsync(expired);
        expiredOutcome.FailureStatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        expiredOutcome.ErrorCode.Should().Be("SESSION_RELAY_EXPIRED");

        // 3. Tampered body after signing rejected
        var tampered = CreateSignedRequest(
            "POST",
            "/api/v1/auth/sso/handoff",
            """{"code":"a"}""",
            clock.Current,
            nonce: "nonce-unique-3333333333"
        );
        tampered.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("""{"code":"tampered"}"""));
        var tamperedOutcome = await auth.AuthenticateAsync(tampered);
        tamperedOutcome.FailureStatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        tamperedOutcome.ErrorCode.Should().Be("SESSION_RELAY_INVALID_SIGNATURE");

        // 4. Partial header set rejected
        var partial = CreateSignedRequest(
            "POST",
            "/api/v1/auth/sso/handoff",
            "{}",
            clock.Current,
            nonce: "nonce-unique-4444444444"
        );
        partial.Request.Headers.Remove(SessionRelayAuthenticator.SignatureHeader);
        var partialOutcome = await auth.AuthenticateAsync(partial);
        partialOutcome.FailureStatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        partialOutcome.ErrorCode.Should().Be("SESSION_RELAY_MISSING_HEADERS");

        // 5. Missing/short secret when enabled fails closed with 503
        var (weakAuth, _, _) = CreateAuthenticator(
            new CentralFederationOptions
            {
                Enabled = true,
                EnableCustomDomainFirstPartySessionRelay = true,
                SessionRelayHmacSecret = "too-short",
            }
        );
        var weakReq = CreateSignedRequest("POST", "/api/v1/auth/sso/handoff", "{}", clock.Current);
        var weakOutcome = await weakAuth.AuthenticateAsync(weakReq);
        weakOutcome.FailureStatusCode.Should().Be(StatusCodes.Status503ServiceUnavailable);
        weakOutcome.ErrorCode.Should().Be("SESSION_RELAY_MISCONFIGURED");
    }

    [Fact]
    public async Task CookieAuthMiddleware_RelayDoesNotEmitRefreshHeaders_OnErrorOrTokenlessSuccess()
    {
        var (auth, _, clock) = CreateAuthenticator();
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns("Production");

        var middleware = new CookieAuthMiddleware(
            async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync(
                    """{"purpose":"login","requires2FA":true}""",
                    Encoding.UTF8
                );
            },
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            MsOptions.Create(new CookieAuthOptions()),
            MsOptions.Create(new BrandingSettings()),
            auth
        );

        var req = CreateSignedRequest(
            "POST",
            "/api/v1/auth/sso/handoff",
            """{"code":"c","state":"s"}""",
            clock.Current,
            nonce: "nonce-tokenless-123456"
        );
        await middleware.InvokeAsync(req);

        req.Response.Headers.ContainsKey(SessionRelayAuthenticator.ResponseRefreshTokenHeader)
            .Should()
            .BeFalse();
        req.Response.Headers.ContainsKey(SessionRelayAuthenticator.ResponseRefreshMaxAgeHeader)
            .Should()
            .BeFalse();
    }

    [Theory]
    [InlineData(
        null,
        "user",
        true,
        "/api/v1/auth/user/refresh",
        "SESSION_ROTATED_SIGN_IN_REQUIRED"
    )]
    [InlineData(
        null,
        "customer_account",
        true,
        "/api/v1/auth/customer-account/refresh",
        "SESSION_ROTATED_SIGN_IN_REQUIRED"
    )]
    [InlineData(
        null,
        "customer_account",
        true,
        "/api/v1/auth/customer-account/force-change-password",
        "PASSWORD_CHANGED_SIGN_IN_REQUIRED"
    )]
    [InlineData(
        null,
        "user",
        true,
        "/api/v1/users/enc-user-1/change-password",
        "PASSWORD_CHANGED_SIGN_IN_REQUIRED"
    )]
    [InlineData(null, "user")]
    [InlineData("invalid", "user")]
    [InlineData(RetiredIdentityContract.PrincipalType, RetiredIdentityContract.PrincipalType)]
    [InlineData("customer_account", "Customer_Account")]
    [InlineData("user", "user", false)]
    [InlineData("customer_account", "user")]
    [InlineData("user", "customer_account")]
    public async Task Relay_RejectsInvalidOrConflictingFamilyWithoutReturningTokens(
        string? validatedFamily,
        string declaredFamily,
        bool includeAccess = true,
        string path = "/api/v1/auth/sso/handoff",
        string expectedCode = "INVALID_RELAY_PRINCIPAL"
    )
    {
        var (auth, _, clock) = CreateAuthenticator();
        var jwt = Substitute.For<Identity.Application.Abstractions.IJwtService>();
        jwt.GetRelayResponsePrincipalType("issued-access").Returns(validatedFamily);
        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(Identity.Application.Abstractions.IJwtService)).Returns(jwt);
        var context = CreateSignedRequest("POST", path, "{}", clock.Current);
        context.RequestServices = services;
        context.Request.Headers[SessionRelayAuthenticator.ResponsePrincipalTypeHeader] =
            declaredFamily;
        var middleware = new CookieAuthMiddleware(
            async ctx =>
            {
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync(
                    System.Text.Json.JsonSerializer.Serialize(
                        new
                        {
                            type = declaredFamily,
                            accessToken = includeAccess ? "issued-access" : null,
                            refreshToken = "issued-refresh",
                        }
                    )
                );
            },
            Substitute.For<IWebHostEnvironment>(),
            NullLogger<CookieAuthMiddleware>.Instance,
            MsOptions.Create(new CookieAuthOptions()),
            MsOptions.Create(new BrandingSettings()),
            auth
        );

        await middleware.InvokeAsync(context);

        context
            .Response.StatusCode.Should()
            .Be(
                expectedCode == "INVALID_RELAY_PRINCIPAL"
                    ? StatusCodes.Status502BadGateway
                    : StatusCodes.Status401Unauthorized
            );
        context.Response.Headers.CacheControl.ToString().Should().Be("no-store");
        context
            .Response.Headers.ContainsKey(SessionRelayAuthenticator.ResponseRefreshTokenHeader)
            .Should()
            .BeFalse();
        context
            .Response.Headers.ContainsKey(SessionRelayAuthenticator.ResponsePrincipalTypeHeader)
            .Should()
            .BeFalse();
        context.Response.Headers.SetCookie.Count.Should().Be(0);
        context.Response.Body.Position = 0;
        var json = await new StreamReader(context.Response.Body).ReadToEndAsync();
        json.Should()
            .Be(System.Text.Json.JsonSerializer.Serialize(new { errorCode = expectedCode }));
    }

    [Fact]
    public async Task CookieAuthMiddleware_RelayRefreshRequest_PreservesJsonBodyRefreshTokenAndEmitsNewRelayHeaders()
    {
        var (auth, _, clock) = CreateAuthenticator();
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns("Production");
        string? observedRequestBody = null;

        var middleware = new CookieAuthMiddleware(
            async ctx =>
            {
                ctx.Request.Body.Position = 0;
                observedRequestBody = await new StreamReader(
                    ctx.Request.Body,
                    Encoding.UTF8
                ).ReadToEndAsync();
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                ctx.Response.ContentType = "application/json";
                await ctx.Response.WriteAsync(
                    """{"accessToken":"jwt-rotated","refreshToken":"rt-rotated"}""",
                    Encoding.UTF8
                );
            },
            env,
            NullLogger<CookieAuthMiddleware>.Instance,
            MsOptions.Create(new CookieAuthOptions { CookieMaxAge = TimeSpan.FromDays(7) }),
            MsOptions.Create(new BrandingSettings()),
            auth
        );

        var relayRefresh = CreateSignedRequest(
            "POST",
            "/api/v1/auth/customer-account/refresh",
            """{"refreshToken":"rt-from-relay-json"}""",
            clock.Current,
            nonce: "nonce-refresh-json-1234"
        );
        relayRefresh.Request.Headers.Cookie = "scr_refresh_token=stale-browser-cookie";

        var jwt = Substitute.For<Identity.Application.Abstractions.IJwtService>();
        jwt.GetRelayResponsePrincipalType("jwt-rotated").Returns("customer_account");
        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(Identity.Application.Abstractions.IJwtService)).Returns(jwt);
        relayRefresh.RequestServices = services;
        await middleware.InvokeAsync(relayRefresh);
        relayRefresh
            .Response.Headers[SessionRelayAuthenticator.ResponsePrincipalTypeHeader]
            .ToString()
            .Should()
            .Be("customer_account");

        observedRequestBody.Should().Be("""{"refreshToken":"rt-from-relay-json"}""");
        relayRefresh
            .Response.Headers[SessionRelayAuthenticator.ResponseRefreshTokenHeader]
            .ToString()
            .Should()
            .Be("rt-rotated");
        relayRefresh.Response.Body.Position = 0;
        var outJson = await new StreamReader(relayRefresh.Response.Body).ReadToEndAsync();
        outJson.Should().NotContain("rt-rotated");
        outJson.Should().Contain("jwt-rotated");
    }
}
