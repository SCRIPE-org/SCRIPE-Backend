using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using API.Controllers;
using API.Extensions;
using API.Middleware;
using API.Security;
using Asp.Versioning;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using StackExchange.Redis;

namespace API.UnitTests.Security;

/// <summary>
/// HTTP pipeline integration tests for transport-aware <c>"token-refresh"</c> rate limiting
/// (<c>F-BE-ARCH-04</c>) and Coach-App JSON-body + <c>Origin == null</c> compatibility (<c>F-BE-ARCH-08</c>).
/// </summary>
public sealed class TokenRefreshRateLimitAndMobileContractTests
{
    private static async Task<(WebApplication App, HttpClient Client)> StartAuthRefreshHostAsync(
        ISender mediator,
        int natLimit,
        int perTokenLimit,
        bool includeCookieAuth = true,
        int globalLimit = 5000,
        TimeProvider? timeProvider = null
    )
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = Environments.Development, Args = [] }
        );
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["RateLimiting:Enabled"] = "true",
                ["RateLimiting:GlobalLimit"] = globalLimit.ToString(),
                ["RateLimiting:TokenRefreshNatLimit"] = natLimit.ToString(),
                ["RateLimiting:TokenRefreshPerTokenLimit"] = perTokenLimit.ToString(),
                ["ForwardedHeaders:Enabled"] = "true",
                ["ForwardedHeaders:TrustLoopback"] = "true",
                ["ForwardedHeaders:ForwardLimit"] = "1",
            }
        );
        builder.WebHost.ConfigureKestrel(opts => opts.Listen(IPAddress.Loopback, 0));

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        builder.Services.AddSingleton(mediator);
        builder.Services.AddSingleton(localizer);
        builder.Services.Configure<BrandingSettings>(_ => { });
        builder.Services.Configure<CookieAuthOptions>(_ => { });
        builder.Services.Configure<CentralFederationOptions>(_ => { });
        if (timeProvider is not null)
        {
            builder.Services.AddSingleton(timeProvider);
        }
        builder.Services.AddSingleton<IRateLimitCounterStore>(
            new InMemoryRateLimitCounterStore(timeProvider)
        );
        builder.Services.AddForwardedHeadersConfiguration(builder.Configuration);
        builder.Services.AddRateLimitingConfiguration(builder.Configuration);
        builder
            .Services.AddControllers()
            .AddApplicationPart(typeof(CustomerAccountAuthController).Assembly)
            .AddJsonOptions(opts =>
            {
                opts.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
                opts.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            });
        builder
            .Services.AddApiVersioning(opts =>
            {
                opts.DefaultApiVersion = new ApiVersion(1, 0);
                opts.AssumeDefaultVersionWhenUnspecified = false;
                opts.ApiVersionReader = new UrlSegmentApiVersionReader();
            })
            .AddMvc();

        var app = builder.Build();
        app.UseForwardedHeadersConfiguration();
        if (includeCookieAuth)
        {
            app.UseCookieAuth();
        }
        else
        {
            app.Use(
                async (ctx, next) =>
                {
                    if (ctx.Request.Headers.ContainsKey("X-Test-Simulate-Cookie-Consumed"))
                    {
                        ctx.Items[CookieAuthMiddleware.CookieConsumedContextKey] = true;
                    }

                    await next();
                }
            );
        }
        app.UseRateLimitingConfiguration(builder.Configuration);
        app.MapControllers();

        await app.StartAsync();
        var client = new HttpClient(new HttpClientHandler { UseCookies = false })
        {
            BaseAddress = new Uri(app.Urls.Single()),
        };
        return (app, client);
    }

    [Fact]
    public async Task MobileJsonBodyRefresh_BehindSharedNat_AllowsDistinctCoaches_AndThrottlesSingleTokenBurstWithoutRevocation()
    {
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<RefreshTokenCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var cmd = ci.Arg<RefreshTokenCommand>();
                return cmd.RefreshToken == "revoked-mobile-token"
                    ? Result.Failure<TokenResponse>(
                        Error.Unauthorized(ErrorCodes.SessionRevoked, "Session revoked")
                    )
                    : Result.Success(
                        new TokenResponse(
                            "jwt-mobile-ok",
                            $"next-{cmd.RefreshToken}",
                            DateTime.UtcNow.AddMinutes(30)
                        )
                    );
            });

        var (app, client) = await StartAuthRefreshHostAsync(
            mediator,
            natLimit: 30,
            perTokenLimit: 2
        );

        try
        {
            const string stadiumNatIp = "198.51.100.77";

            // 1. 15 distinct Coach-App mobile clients behind the same stadium NAT (Origin: null, zero cookies)
            for (var i = 0; i < 15; i++)
            {
                using var req = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/customer-account/refresh"
                );
                req.Headers.Add("X-Forwarded-For", stadiumNatIp);
                req.Content = JsonContent.Create(new { refreshToken = $"coach-token-{i}" });
                var resp = await client.SendAsync(req);
                resp.StatusCode.Should().Be(HttpStatusCode.OK);
            }

            // 2. Single abusive mobile token exceeding perTokenLimit=2 -> HTTP 429 + Retry-After + RATE_LIMIT_EXCEEDED
            //    BEFORE reaching RefreshTokenCommandHandler (never revokes the underlying token).
            mediator.ClearReceivedCalls();
            for (var attempt = 0; attempt < 2; attempt++)
            {
                using var okReq = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/customer-account/refresh"
                );
                okReq.Headers.Add("X-Forwarded-For", stadiumNatIp);
                okReq.Content = JsonContent.Create(new { refreshToken = "burst-mobile-token" });
                (await client.SendAsync(okReq)).StatusCode.Should().Be(HttpStatusCode.OK);
            }

            using (
                var limitedReq = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/customer-account/refresh"
                )
            )
            {
                limitedReq.Headers.Add("X-Forwarded-For", stadiumNatIp);
                limitedReq.Content = JsonContent.Create(
                    new { refreshToken = "burst-mobile-token" }
                );
                var limitedResp = await client.SendAsync(limitedReq);
                limitedResp.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
                limitedResp.Headers.RetryAfter.Should().NotBeNull();

                var body = JsonDocument.Parse(await limitedResp.Content.ReadAsStringAsync());
                body.RootElement.GetProperty("statusCode").GetInt32().Should().Be(429);
                body.RootElement.GetProperty("errorCode")
                    .GetString()
                    .Should()
                    .Be(ErrorCodes.RateLimitExceeded);
            }

            await mediator
                .Received(2)
                .Send(Arg.Any<RefreshTokenCommand>(), Arg.Any<CancellationToken>());

            // 3. Authoritative revoked token cleanly returns 401 + ErrorResponse.errorCode = SESSION_REVOKED (F-BE-ARCH-08)
            using (
                var revokedReq = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/customer-account/refresh"
                )
            )
            {
                revokedReq.Headers.Add("X-Forwarded-For", "198.51.100.88");
                revokedReq.Content = JsonContent.Create(
                    new { refreshToken = "revoked-mobile-token" }
                );
                var revokedResp = await client.SendAsync(revokedReq);
                revokedResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

                var errBody = JsonDocument.Parse(await revokedResp.Content.ReadAsStringAsync());
                errBody.RootElement.GetProperty("statusCode").GetInt32().Should().Be(401);
                errBody
                    .RootElement.GetProperty("errorCode")
                    .GetString()
                    .Should()
                    .Be(ErrorCodes.SessionRevoked);
            }
        }
        finally
        {
            client.Dispose();
            await app.DisposeAsync();
        }
    }

    [Fact]
    public async Task CookieRefresh_AndNatAggregateCeiling_EnforceChainedMiddlewareBucketsWith429Metadata()
    {
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<RefreshTokenCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new TokenResponse("jwt-web", "rt-next", DateTime.UtcNow.AddMinutes(30))
                )
            );

        var (app, client) = await StartAuthRefreshHostAsync(
            mediator,
            natLimit: 5,
            perTokenLimit: 2
        );

        try
        {
            const string corpIp = "203.0.113.200";

            // Cookie A repeats 2x OK, 3rd hits middleware per-cookie bucket (429 + RATE_LIMIT_EXCEEDED + Retry-After)
            for (var i = 0; i < 2; i++)
            {
                using var req = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/admin/refresh"
                );
                req.Headers.Add("X-Forwarded-For", corpIp);
                req.Headers.Add("Cookie", "scripe_refresh_token=cookie-session-A");
                req.Content = JsonContent.Create(new { });
                var okResp = await client.SendAsync(req);
                okResp
                    .StatusCode.Should()
                    .Be(
                        HttpStatusCode.OK,
                        $"cookie-A #{i}: {(int)okResp.StatusCode} {await okResp.Content.ReadAsStringAsync()}"
                    );
            }

            using (
                var cookieLimited = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/admin/refresh"
                )
            )
            {
                cookieLimited.Headers.Add("X-Forwarded-For", corpIp);
                cookieLimited.Headers.Add("Cookie", "scripe_refresh_token=cookie-session-A");
                cookieLimited.Content = JsonContent.Create(new { });
                var limitedResp = await client.SendAsync(cookieLimited);
                limitedResp.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
                limitedResp.Headers.RetryAfter.Should().NotBeNull();

                var json = JsonDocument.Parse(await limitedResp.Content.ReadAsStringAsync());
                json.RootElement.GetProperty("errorCode")
                    .GetString()
                    .Should()
                    .Be(ErrorCodes.RateLimitExceeded);
            }

            // Distinct Cookie B behind same NAT IP still has independent per-token budget until NAT ceiling=5
            for (var i = 0; i < 2; i++)
            {
                using var reqB = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/admin/refresh"
                );
                reqB.Headers.Add("X-Forwarded-For", corpIp);
                reqB.Headers.Add("Cookie", "scripe_refresh_token=cookie-session-B");
                reqB.Content = JsonContent.Create(new { });
                var okRespB = await client.SendAsync(reqB);
                okRespB
                    .StatusCode.Should()
                    .Be(
                        HttpStatusCode.OK,
                        $"cookie-B #{i}: {(int)okRespB.StatusCode} {await okRespB.Content.ReadAsStringAsync()}"
                    );
            }

            // Cookie A's per-token rejection did NOT consume a NAT slot (nat=4/5), so cookie C gets the 5th NAT slot...
            using (
                var natFifthOk = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/admin/refresh"
                )
            )
            {
                natFifthOk.Headers.Add("X-Forwarded-For", corpIp);
                natFifthOk.Headers.Add("Cookie", "scripe_refresh_token=cookie-session-C");
                natFifthOk.Content = JsonContent.Create(new { });
                var fifthResp = await client.SendAsync(natFifthOk);
                fifthResp.StatusCode.Should().Be(HttpStatusCode.OK);
            }

            // ...and the 6th NAT permit attempt from corpIp hits the NAT aggregate ceiling=5 with 429 metadata
            using (
                var natLimited = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/admin/refresh"
                )
            )
            {
                natLimited.Headers.Add("X-Forwarded-For", corpIp);
                natLimited.Headers.Add("Cookie", "scripe_refresh_token=cookie-session-C");
                natLimited.Content = JsonContent.Create(new { });
                var natResp = await client.SendAsync(natLimited);
                natResp.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
                natResp.Headers.RetryAfter.Should().NotBeNull();

                var natJson = JsonDocument.Parse(await natResp.Content.ReadAsStringAsync());
                natJson
                    .RootElement.GetProperty("errorCode")
                    .GetString()
                    .Should()
                    .Be(ErrorCodes.RateLimitExceeded);
            }
        }
        finally
        {
            client.Dispose();
            await app.DisposeAsync();
        }
    }

    [Fact]
    public async Task CookieBodyDualTokenSmuggling_IsRejectedWith400_AndNeverBypassesPerTokenLimit()
    {
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<RefreshTokenCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new TokenResponse("jwt-ok", "rt-next", DateTime.UtcNow.AddMinutes(30))
                )
            );

        // 1. Full pipeline (CookieAuthMiddleware + RateLimiting): decoy cookie + victim JSON body
        //    (including case-variant RefreshToken) is rejected immediately with 400 and never hits mediator.
        var (fullApp, fullClient) = await StartAuthRefreshHostAsync(
            mediator,
            natLimit: 120,
            perTokenLimit: 2,
            includeCookieAuth: true
        );
        try
        {
            const string attackerIp = "198.51.100.91";
            for (var i = 0; i < 4; i++)
            {
                using var smuggleReq = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/customer-account/refresh"
                );
                smuggleReq.Headers.Add("X-Forwarded-For", attackerIp);
                smuggleReq.Headers.Add("Cookie", $"scripe_refresh_token=decoy-cookie-{i}");
                smuggleReq.Content = new StringContent(
                    i % 2 == 0
                        ? """{"refreshToken":"victim-target-token"}"""
                        : """{"REFRESHTOKEN":"victim-target-token"}""",
                    System.Text.Encoding.UTF8,
                    "application/json"
                );
                var resp = await fullClient.SendAsync(smuggleReq);
                resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
                var err = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                err.RootElement.GetProperty("errorCode")
                    .GetString()
                    .Should()
                    .Be(ErrorCodes.ValidationFailed);
            }

            await mediator
                .Received(0)
                .Send(Arg.Any<RefreshTokenCommand>(), Arg.Any<CancellationToken>());

            // Legitimate identical cookie + body value still uses cookie/per-token limit cleanly
            for (var i = 0; i < 2; i++)
            {
                using var sameReq = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/customer-account/refresh"
                );
                sameReq.Headers.Add("X-Forwarded-For", attackerIp);
                sameReq.Headers.Add("Cookie", "scripe_refresh_token=matching-token");
                sameReq.Content = JsonContent.Create(new { refreshToken = "matching-token" });
                (await fullClient.SendAsync(sameReq)).StatusCode.Should().Be(HttpStatusCode.OK);
            }

            using var sameLimited = new HttpRequestMessage(
                HttpMethod.Post,
                "/api/v1/auth/customer-account/refresh"
            );
            sameLimited.Headers.Add("X-Forwarded-For", attackerIp);
            sameLimited.Headers.Add("Cookie", "scripe_refresh_token=matching-token");
            sameLimited.Content = JsonContent.Create(new { refreshToken = "matching-token" });
            (await fullClient.SendAsync(sameLimited))
                .StatusCode.Should()
                .Be(HttpStatusCode.TooManyRequests);
        }
        finally
        {
            fullClient.Dispose();
            await fullApp.DisposeAsync();
        }

        // 2. Controller defense-in-depth without CookieAuthMiddleware:
        //    (a) mismatched cookie + body still returns 400 VALIDATION_ERROR;
        //    (b) pre-marked CookieConsumedContextKey with no recognized matching cookie STILL throttles
        //        the body token at perTokenLimit=2 (429 RATE_LIMIT_EXCEEDED).
        mediator.ClearReceivedCalls();
        var (ctrlApp, ctrlClient) = await StartAuthRefreshHostAsync(
            mediator,
            natLimit: 120,
            perTokenLimit: 2,
            includeCookieAuth: false
        );
        try
        {
            const string ip = "198.51.100.92";
            using (
                var mismatchReq = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/admin/refresh"
                )
            )
            {
                mismatchReq.Headers.Add("X-Forwarded-For", ip);
                mismatchReq.Headers.Add("Cookie", "scripe_refresh_token=decoy-cookie");
                mismatchReq.Content = JsonContent.Create(
                    new { refreshToken = "victim-admin-token" }
                );
                var mismatchResp = await ctrlClient.SendAsync(mismatchReq);
                mismatchResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
                var body = JsonDocument.Parse(await mismatchResp.Content.ReadAsStringAsync());
                body.RootElement.GetProperty("errorCode")
                    .GetString()
                    .Should()
                    .Be(ErrorCodes.ValidationFailed);
            }

            await mediator
                .Received(0)
                .Send(Arg.Any<RefreshTokenCommand>(), Arg.Any<CancellationToken>());

            for (var i = 0; i < 2; i++)
            {
                using var req = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/admin/refresh"
                );
                req.Headers.Add("X-Forwarded-For", ip);
                req.Headers.Add("X-Test-Simulate-Cookie-Consumed", "true");
                req.Headers.Add("Cookie", $"unrecognized_cookie=decoy-{i}");
                req.Content = JsonContent.Create(new { refreshToken = "victim-admin-token" });
                (await ctrlClient.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.OK);
            }

            using var throttled = new HttpRequestMessage(
                HttpMethod.Post,
                "/api/v1/auth/admin/refresh"
            );
            throttled.Headers.Add("X-Forwarded-For", ip);
            throttled.Headers.Add("X-Test-Simulate-Cookie-Consumed", "true");
            throttled.Headers.Add("Cookie", "unrecognized_cookie=decoy-99");
            throttled.Content = JsonContent.Create(new { refreshToken = "victim-admin-token" });
            var throttledResp = await ctrlClient.SendAsync(throttled);
            throttledResp.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
            var throttledJson = JsonDocument.Parse(await throttledResp.Content.ReadAsStringAsync());
            throttledJson
                .RootElement.GetProperty("errorCode")
                .GetString()
                .Should()
                .Be(ErrorCodes.RateLimitExceeded);
        }
        finally
        {
            ctrlClient.Dispose();
            await ctrlApp.DisposeAsync();
        }
    }

    [Fact]
    public async Task CookieAuthMiddleware_DuplicateJsonProperties_Returns400WithoutThrowing500()
    {
        var mediator = Substitute.For<ISender>();
        var (app, client) = await StartAuthRefreshHostAsync(
            mediator,
            natLimit: 120,
            perTokenLimit: 10,
            includeCookieAuth: true
        );

        try
        {
            foreach (
                var payload in new[]
                {
                    """{"refreshToken":"valid-cookie","refreshToken":"valid-cookie"}""",
                    """{"meta":{"k":1,"k":2},"other":"ok"}""",
                }
            )
            {
                using var req = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/customer-account/refresh"
                );
                req.Headers.Add("X-Forwarded-For", "198.51.100.93");
                req.Headers.Add("Cookie", "scripe_refresh_token=valid-cookie");
                req.Content = new StringContent(
                    payload,
                    System.Text.Encoding.UTF8,
                    "application/json"
                );
                var resp = await client.SendAsync(req);
                resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
                var err = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                err.RootElement.GetProperty("errorCode")
                    .GetString()
                    .Should()
                    .Be(ErrorCodes.ValidationFailed);
            }

            await mediator
                .Received(0)
                .Send(Arg.Any<RefreshTokenCommand>(), Arg.Any<CancellationToken>());
        }
        finally
        {
            client.Dispose();
            await app.DisposeAsync();
        }
    }

    [Fact]
    public async Task CookieAuthMiddleware_ManyCaseVariantsAndProperties_NormalizesInSinglePass()
    {
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<RefreshTokenCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new TokenResponse("jwt-ok", "rt-next", DateTime.UtcNow.AddMinutes(30))
                )
            );

        var (app, client) = await StartAuthRefreshHostAsync(
            mediator,
            natLimit: 120,
            perTokenLimit: 10,
            includeCookieAuth: true
        );

        try
        {
            // Generate 1,024 distinct case permutations of "refreshToken" plus 5,000 unrelated props.
            var props = new List<string>(6024);
            const string baseWord = "refreshtoken";
            for (var mask = 0; mask < 1024; mask++)
            {
                var chars = baseWord.ToCharArray();
                for (var bit = 0; bit < 10; bit++)
                {
                    if ((mask & (1 << bit)) != 0)
                    {
                        chars[bit] = char.ToUpperInvariant(chars[bit]);
                    }
                }
                props.Add($"\"{new string(chars)}\":\"cookie-tok-ok\"");
            }

            for (var i = 0; i < 5000; i++)
            {
                props.Add($"\"extraProp{i}\":\"v\"");
            }

            var json = "{" + string.Join(',', props) + "}";
            using var req = new HttpRequestMessage(
                HttpMethod.Post,
                "/api/v1/auth/customer-account/refresh"
            );
            req.Headers.Add("X-Forwarded-For", "198.51.100.94");
            req.Headers.Add("Cookie", "scripe_refresh_token=cookie-tok-ok");
            req.Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            var resp = await client.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            await mediator
                .Received(1)
                .Send(
                    Arg.Is<RefreshTokenCommand>(cmd => cmd.RefreshToken == "cookie-tok-ok"),
                    Arg.Any<CancellationToken>()
                );
        }
        finally
        {
            client.Dispose();
            await app.DisposeAsync();
        }
    }

    [Fact]
    public async Task CookieRefresh_WithTightGlobalLimit_DoesNotDoubleAcquireGlobalPermits()
    {
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<RefreshTokenCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new TokenResponse("jwt-ok", "rt-next", DateTime.UtcNow.AddMinutes(30))
                )
            );

        // With GlobalLimit=3, all 3 permitted cookie refresh calls must succeed (previously failed on #2 due to double-consume).
        var (app, client) = await StartAuthRefreshHostAsync(
            mediator,
            natLimit: 10,
            perTokenLimit: 2,
            includeCookieAuth: true,
            globalLimit: 3
        );

        try
        {
            const string ip = "198.51.100.95";
            foreach (var cookie in new[] { "cookie-g-1", "cookie-g-1", "cookie-g-2" })
            {
                using var req = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/admin/refresh"
                );
                req.Headers.Add("X-Forwarded-For", ip);
                req.Headers.Add("Cookie", $"scripe_refresh_token={cookie}");
                req.Content = JsonContent.Create(new { });
                var resp = await client.SendAsync(req);
                resp.StatusCode.Should().Be(HttpStatusCode.OK);
            }

            using var fourthReq = new HttpRequestMessage(
                HttpMethod.Post,
                "/api/v1/auth/admin/refresh"
            );
            fourthReq.Headers.Add("X-Forwarded-For", ip);
            fourthReq.Headers.Add("Cookie", "scripe_refresh_token=cookie-g-2");
            fourthReq.Content = JsonContent.Create(new { });
            (await client.SendAsync(fourthReq))
                .StatusCode.Should()
                .Be(HttpStatusCode.TooManyRequests);
        }
        finally
        {
            client.Dispose();
            await app.DisposeAsync();
        }
    }

    [Fact]
    public async Task SlidingWindowRefresh_AndBodyLimit_ResetExactlyAfterOneMinuteWindow_AndHonorsRedisZsetLua()
    {
        var clock = new TestTimeProvider(new DateTimeOffset(2026, 12, 16, 12, 0, 5, TimeSpan.Zero));
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(Arg.Any<RefreshTokenCommand>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var cmd = ci.Arg<RefreshTokenCommand>();
                return cmd.RefreshToken == "never-issued-body-token"
                    ? Result.Failure<TokenResponse>(
                        Error.Unauthorized(ErrorCodes.SessionInvalidToken, "Invalid")
                    )
                    : Result.Success(
                        new TokenResponse("jwt-ok", "rt-next", DateTime.UtcNow.AddMinutes(30))
                    );
            });

        var (app, client) = await StartAuthRefreshHostAsync(
            mediator,
            natLimit: 20,
            perTokenLimit: 2,
            includeCookieAuth: true,
            globalLimit: 5000,
            timeProvider: clock
        );

        try
        {
            // Verify rate-body-3 via production DI registration (no manual Configure<RateLimitingSettings>):
            // 2 invalid-token attempts -> 401; 3rd identical body token -> 429 RATE_LIMIT_EXCEEDED.
            for (var i = 0; i < 2; i++)
            {
                using var req = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/customer-account/refresh"
                );
                req.Headers.Add("X-Forwarded-For", "198.51.100.96");
                req.Content = JsonContent.Create(new { refreshToken = "never-issued-body-token" });
                (await client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            }

            using (
                var bodyThird = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/customer-account/refresh"
                )
            )
            {
                bodyThird.Headers.Add("X-Forwarded-For", "198.51.100.96");
                bodyThird.Content = JsonContent.Create(
                    new { refreshToken = "never-issued-body-token" }
                );
                var resp3 = await client.SendAsync(bodyThird);
                resp3.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
            }

            // Verify rate-admin-after: 2 admin cookie requests early in minute bucket + 3rd throttled ->
            // advancing clock by 60s MUST immediately allow the untouched admin cookie again.
            for (var i = 0; i < 2; i++)
            {
                using var req = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/admin/refresh"
                );
                req.Headers.Add("X-Forwarded-For", "198.51.100.97");
                req.Headers.Add("Cookie", "scripe_refresh_token=admin-cookie-window");
                req.Content = JsonContent.Create(new { });
                (await client.SendAsync(req)).StatusCode.Should().Be(HttpStatusCode.OK);
            }

            using (
                var blocked = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/admin/refresh")
            )
            {
                blocked.Headers.Add("X-Forwarded-For", "198.51.100.97");
                blocked.Headers.Add("Cookie", "scripe_refresh_token=admin-cookie-window");
                blocked.Content = JsonContent.Create(new { });
                (await client.SendAsync(blocked))
                    .StatusCode.Should()
                    .Be(HttpStatusCode.TooManyRequests);
            }

            clock.Advance(TimeSpan.FromSeconds(60));

            using (
                var afterWindow = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/admin/refresh"
                )
            )
            {
                afterWindow.Headers.Add("X-Forwarded-For", "198.51.100.97");
                afterWindow.Headers.Add("Cookie", "scripe_refresh_token=admin-cookie-window");
                afterWindow.Content = JsonContent.Create(new { });
                (await client.SendAsync(afterWindow)).StatusCode.Should().Be(HttpStatusCode.OK);
            }
        }
        finally
        {
            client.Dispose();
            await app.DisposeAsync();
        }

        // Verify RedisRateLimitCounterStore evaluates sorted-set ZREMRANGEBYSCORE/ZCARD Lua for slidingWindow=true
        var db = Substitute.For<IDatabase>();
        var mux = Substitute.For<IConnectionMultiplexer>();
        mux.GetDatabase(Arg.Any<int>(), Arg.Any<object?>()).Returns(db);
        string? capturedScript = null;
        RedisKey[]? capturedKeys = null;
        db.ScriptEvaluateAsync(
                Arg.Do<string>(s => capturedScript = s),
                Arg.Do<RedisKey[]?>(k => capturedKeys = k),
                Arg.Any<RedisValue[]?>(),
                Arg.Any<CommandFlags>()
            )
            .Returns(
                RedisResult.Create([RedisResult.Create(1L), RedisResult.Create(0L)]),
                RedisResult.Create([RedisResult.Create(0L), RedisResult.Create(42_000L)])
            );

        var redisStore = new RedisRateLimitCounterStore(
            mux,
            NullLogger<RedisRateLimitCounterStore>.Instance,
            failClosedOnError: true,
            timeProvider: clock
        );
        var ok = await redisStore.TryAcquireAsync(
            "token-refresh:tok:1.2.3.4:abc",
            TimeSpan.FromMinutes(1),
            2,
            slidingWindow: true
        );
        var limited = await redisStore.TryAcquireAsync(
            "token-refresh:tok:1.2.3.4:abc",
            TimeSpan.FromMinutes(1),
            2,
            slidingWindow: true
        );

        ok.IsAcquired.Should().BeTrue();
        limited.IsAcquired.Should().BeFalse();
        limited.RetryAfter.Should().Be(TimeSpan.FromSeconds(42));
        capturedScript.Should().Contain("ZREMRANGEBYSCORE");
        capturedKeys.Should().ContainSingle(k => k.ToString().StartsWith("rl:sw:"));
    }

    [Fact]
    public async Task CookieRefreshRateLimiter_TracksIdleDuration_AndEvictionPreservesDistributedCounters()
    {
        var clock = new TestTimeProvider(new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero));
        var store = new InMemoryRateLimitCounterStore(clock);

        var firstPartition = new CookieRefreshRateLimiter(
            store,
            "198.51.100.98",
            "tokhash1",
            perTokenLimit: 2,
            natLimit: 10,
            timeProvider: clock
        );

        firstPartition.IdleDuration.Should().Be(TimeSpan.Zero);
        using (var l1 = await firstPartition.AcquireAsync(1))
        {
            l1.IsAcquired.Should().BeTrue();
        }

        clock.Advance(TimeSpan.FromSeconds(25));
        firstPartition.IdleDuration.Should().Be(TimeSpan.FromSeconds(25));

        using (var l2 = await firstPartition.AcquireAsync(1))
        {
            l2.IsAcquired.Should().BeTrue();
        }
        firstPartition.IdleDuration.Should().Be(TimeSpan.Zero);

        // Simulate DefaultPartitionedRateLimiter evicting/disposing the idle partition,
        // then creating a new partition wrapper backed by the same IRateLimitCounterStore.
        firstPartition.Dispose();

        using var recreatedPartition = new CookieRefreshRateLimiter(
            store,
            "198.51.100.98",
            "tokhash1",
            perTokenLimit: 2,
            natLimit: 10,
            timeProvider: clock
        );
        using var thirdAttempt = await recreatedPartition.AcquireAsync(1);
        thirdAttempt.IsAcquired.Should().BeFalse();
        thirdAttempt.TryGetMetadata(MetadataName.RetryAfter.Name, out _).Should().BeTrue();
    }

    private sealed class TestTimeProvider(DateTimeOffset initialUtc) : TimeProvider
    {
        private long _utcTicks = initialUtc.UtcTicks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override DateTimeOffset GetUtcNow() =>
            new(Interlocked.Read(ref _utcTicks), TimeSpan.Zero);

        public override long GetTimestamp() => Interlocked.Read(ref _utcTicks);

        public void Advance(TimeSpan delta) => Interlocked.Add(ref _utcTicks, delta.Ticks);
    }
}
