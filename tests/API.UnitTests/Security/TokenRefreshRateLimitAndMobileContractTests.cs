using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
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
using NSubstitute;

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
        int perTokenLimit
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
                ["RateLimiting:GlobalLimit"] = "5000",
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
        builder.Services.Configure<RateLimitingSettings>(
            builder.Configuration.GetSection(RateLimitingSettings.SectionName)
        );
        builder.Services.AddSingleton<IRateLimitCounterStore>(new InMemoryRateLimitCounterStore());
        builder.Services.AddForwardedHeadersConfiguration(builder.Configuration);
        builder.Services.AddRateLimitingConfiguration(builder.Configuration);
        builder
            .Services.AddControllers()
            .AddApplicationPart(typeof(UserAuthController).Assembly)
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
        app.UseCookieAuth();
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
                    "/api/v1/auth/user/refresh"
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
                    "/api/v1/auth/user/refresh"
                );
                okReq.Headers.Add("X-Forwarded-For", stadiumNatIp);
                okReq.Content = JsonContent.Create(new { refreshToken = "burst-mobile-token" });
                (await client.SendAsync(okReq)).StatusCode.Should().Be(HttpStatusCode.OK);
            }

            using (
                var limitedReq = new HttpRequestMessage(
                    HttpMethod.Post,
                    "/api/v1/auth/user/refresh"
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
                    "/api/v1/auth/user/refresh"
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
}
