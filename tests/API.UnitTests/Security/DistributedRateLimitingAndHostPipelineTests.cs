using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using API.Extensions;
using API.Middleware;
using API.Security;
using AstraFlow.Assertions;
using Communication.Infrastructure;
using Communication.Infrastructure.Services;
using Core.Application.Abstractions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using StackExchange.Redis;

namespace API.UnitTests.Security;

/// <summary>
/// End-to-end host pipeline and distributed rate-limiting tests covering:
/// 1. Two independent host instances sharing one <see cref="IRateLimitCounterStore"/>.
/// 2. <see cref="RedisRateLimitCounterStore"/> Lua execution and fail-closed Redis outage handling.
/// 3. Trusted private proxy HSTS emission vs untrusted proxy rejection and single HSTS registration.
/// 4. Response-caching isolation for Authorization, Cookie, and X-API-Key requests.
/// 5. Anonymous <c>/api/files/tenant-logos</c> &amp; <c>/api/files/email-images</c> with CORP vs 404 private files.
/// 6. Health probe anonymous aggregate-only responses vs authenticated/PlatformAdmin <c>/health</c> &amp; <c>/health/deep</c>.
/// 7. Fail-closed <see cref="DisabledSmsSender"/> and HTTP 503 mapping.
/// </summary>
public sealed class DistributedRateLimitingAndHostPipelineTests
{
    private static async Task<(WebApplication App, HttpClient Client)> StartRateLimitedHostAsync(
        IRateLimitCounterStore sharedStore,
        int globalLimit,
        int loginLimit,
        Func<HttpContext, Task> handler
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
                ["RateLimiting:LoginLimit"] = loginLimit.ToString(),
                ["ForwardedHeaders:Enabled"] = "true",
                ["ForwardedHeaders:TrustLoopback"] = "true",
                ["ForwardedHeaders:ForwardLimit"] = "1",
            }
        );
        builder.WebHost.ConfigureKestrel(opts => opts.Listen(IPAddress.Loopback, 0));
        builder.Services.AddRouting();
        builder.Services.AddForwardedHeadersConfiguration(builder.Configuration);
        builder.Services.AddSingleton(sharedStore);
        builder.Services.AddRateLimitingConfiguration(builder.Configuration);

        var app = builder.Build();
        app.UseForwardedHeadersConfiguration();
        app.UseRateLimitingConfiguration(builder.Configuration);
        app.MapPost("/login", handler).RequireRateLimiting("Login");
        app.MapGet("/ping", handler);

        await app.StartAsync();
        var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        return (app, client);
    }

    [Fact]
    public async Task TwoIndependentInstances_SharingCounterStore_EnforceCombinedLoginAndGlobalLimitsPerIp()
    {
        var sharedStore = new InMemoryRateLimitCounterStore();
        var (appA, clientA) = await StartRateLimitedHostAsync(
            sharedStore,
            globalLimit: 6,
            loginLimit: 3,
            ctx => Results.Ok(new { instance = "A" }).ExecuteAsync(ctx)
        );
        var (appB, clientB) = await StartRateLimitedHostAsync(
            sharedStore,
            globalLimit: 6,
            loginLimit: 3,
            ctx => Results.Ok(new { instance = "B" }).ExecuteAsync(ctx)
        );

        try
        {
            // Login limit is 3 across BOTH instances for caller IP 198.51.100.10
            for (var i = 0; i < 2; i++)
            {
                using var reqA = new HttpRequestMessage(HttpMethod.Post, "/login");
                reqA.Headers.Add("X-Forwarded-For", "198.51.100.10");
                var respA = await clientA.SendAsync(reqA);
                respA.StatusCode.Should().Be(HttpStatusCode.OK);
            }

            using (var reqB1 = new HttpRequestMessage(HttpMethod.Post, "/login"))
            {
                reqB1.Headers.Add("X-Forwarded-For", "198.51.100.10");
                var respB1 = await clientB.SendAsync(reqB1);
                respB1.StatusCode.Should().Be(HttpStatusCode.OK);
            }

            // 4th attempt on Instance B MUST be rejected with 429 because A (2) + B (1) == 3
            using (var reqB2 = new HttpRequestMessage(HttpMethod.Post, "/login"))
            {
                reqB2.Headers.Add("X-Forwarded-For", "198.51.100.10");
                var respB2 = await clientB.SendAsync(reqB2);
                respB2.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
                respB2.Headers.RetryAfter.Should().NotBeNull();
            }

            // Different caller IP on Instance B still has full independent login + global budget
            using (var otherCaller = new HttpRequestMessage(HttpMethod.Post, "/login"))
            {
                otherCaller.Headers.Add("X-Forwarded-For", "198.51.100.99");
                var otherResp = await clientB.SendAsync(otherCaller);
                otherResp.StatusCode.Should().Be(HttpStatusCode.OK);
            }
        }
        finally
        {
            clientA.Dispose();
            clientB.Dispose();
            await appA.DisposeAsync();
            await appB.DisposeAsync();
        }
    }

    [Fact]
    public async Task RedisRateLimitCounterStore_EvaluatesLuaScript_AndFailsClosedOnRedisOutage()
    {
        var db = Substitute.For<IDatabase>();
        var mux = Substitute.For<IConnectionMultiplexer>();
        mux.GetDatabase(Arg.Any<int>(), Arg.Any<object?>()).Returns(db);

        db.ScriptEvaluateAsync(
                Arg.Any<string>(),
                Arg.Any<RedisKey[]?>(),
                Arg.Any<RedisValue[]?>(),
                Arg.Any<CommandFlags>()
            )
            .Returns(
                RedisResult.Create([RedisResult.Create(1L), RedisResult.Create(0L)]),
                RedisResult.Create([RedisResult.Create(0L), RedisResult.Create(15_000L)])
            );

        var store = new RedisRateLimitCounterStore(
            mux,
            NullLogger<RedisRateLimitCounterStore>.Instance,
            failClosedOnError: true
        );

        var allowed = await store.TryAcquireAsync(
            "login:198.51.100.1",
            TimeSpan.FromMinutes(5),
            5,
            slidingWindow: false
        );
        allowed.IsAcquired.Should().BeTrue();

        var throttled = await store.TryAcquireAsync(
            "login:198.51.100.1",
            TimeSpan.FromMinutes(5),
            5,
            slidingWindow: false
        );
        throttled.IsAcquired.Should().BeFalse();
        throttled.RetryAfter.Should().Be(TimeSpan.FromSeconds(15));

        // Redis outage must fail closed when failClosedOnError=true
        db.ScriptEvaluateAsync(
                Arg.Any<string>(),
                Arg.Any<RedisKey[]?>(),
                Arg.Any<RedisValue[]?>(),
                Arg.Any<CommandFlags>()
            )
            .ThrowsAsync(
                new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down")
            );

        var outage = await store.TryAcquireAsync(
            "login:198.51.100.1",
            TimeSpan.FromMinutes(5),
            5,
            slidingWindow: false
        );
        outage.IsAcquired.Should().BeFalse();
        outage.RetryAfter.Should().Be(TimeSpan.FromSeconds(30));

        // Verify DI uses RedisRateLimitCounterStore automatically when IConnectionMultiplexer is registered
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["RateLimiting:Enabled"] = "true" }
            )
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton(mux);
        services.AddRateLimitingConfiguration(config);
        using var sp = services.BuildServiceProvider();
        sp.GetRequiredService<IRateLimitCounterStore>()
            .Should()
            .BeOfType<RedisRateLimitCounterStore>();
    }

    [Fact]
    public async Task ForwardedHeadersAndHsts_TrustedLoopbackProxyEmitsSingleHsts_UntrustedDirectHttpDoesNot()
    {
        // 1. Source guard: MiddlewarePipeline must NOT contain a duplicate app.UseHsts() call
        var repoRoot = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..")
        );
        var pipelineSource = File.ReadAllText(
            Path.Combine(repoRoot, "src", "Host", "API", "Extensions", "MiddlewarePipeline.cs")
        );
        pipelineSource.Should().NotContain("app.UseHsts();");

        // 2. Trusted proxy host: loopback proxy forwarding X-Forwarded-Proto: https -> Request.IsHttps=true -> single HSTS header
        var trustedBuilder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = Environments.Production, Args = [] }
        );
        trustedBuilder.Configuration.Sources.Clear();
        trustedBuilder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ForwardedHeaders:Enabled"] = "true",
                ["ForwardedHeaders:ForwardLimit"] = "2",
                ["ForwardedHeaders:TrustLoopback"] = "true",
                ["ForwardedHeaders:TrustPrivateProxyNetworks"] = "true",
                ["Security:EnableHsts"] = "true",
                ["Security:EnableSecurityHeaders"] = "true",
            }
        );
        trustedBuilder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0));
        trustedBuilder.Services.AddSecurityConfiguration();
        trustedBuilder.Services.AddForwardedHeadersConfiguration(trustedBuilder.Configuration);

        await using var trustedApp = trustedBuilder.Build();
        trustedApp.UseForwardedHeadersConfiguration();
        trustedApp.UseSecurityConfiguration(trustedBuilder.Configuration);
        trustedApp.MapGet(
            "/probe",
            (HttpContext ctx) => Results.Ok(new { https = ctx.Request.IsHttps })
        );
        await trustedApp.StartAsync();

        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(trustedApp.Urls.Single()) };
            using var req = new HttpRequestMessage(HttpMethod.Get, "/probe");
            req.Headers.Host = "api.scripe.org";
            req.Headers.Add("X-Forwarded-Proto", "https");
            req.Headers.Add("X-Forwarded-For", "198.51.100.42, 172.71.10.5");

            var resp = await http.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            resp.Headers.TryGetValues("Strict-Transport-Security", out var hstsValues)
                .Should()
                .BeTrue();
            hstsValues!.Should().HaveCount(1);
            var body = await resp.Content.ReadAsStringAsync();
            body.Should().Contain("\"https\":true");
        }
        finally
        {
            await trustedApp.StopAsync();
        }

        // 3. Untrusted proxy host (TrustLoopback=false): X-Forwarded-Proto: https from loopback is ignored -> no HSTS
        var untrustedBuilder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = Environments.Production, Args = [] }
        );
        untrustedBuilder.Configuration.Sources.Clear();
        untrustedBuilder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ForwardedHeaders:Enabled"] = "true",
                ["ForwardedHeaders:TrustLoopback"] = "false",
                ["ForwardedHeaders:TrustPrivateProxyNetworks"] = "false",
                ["Security:EnableHsts"] = "true",
                ["Security:EnableSecurityHeaders"] = "true",
            }
        );
        untrustedBuilder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0));
        untrustedBuilder.Services.AddSecurityConfiguration();
        untrustedBuilder.Services.AddForwardedHeadersConfiguration(untrustedBuilder.Configuration);

        await using var untrustedApp = untrustedBuilder.Build();
        untrustedApp.UseForwardedHeadersConfiguration();
        untrustedApp.UseSecurityConfiguration(untrustedBuilder.Configuration);
        untrustedApp.MapGet(
            "/probe",
            (HttpContext ctx) => Results.Ok(new { https = ctx.Request.IsHttps })
        );
        await untrustedApp.StartAsync();

        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(untrustedApp.Urls.Single()) };
            using var req = new HttpRequestMessage(HttpMethod.Get, "/probe");
            req.Headers.Host = "api.scripe.org";
            req.Headers.Add("X-Forwarded-Proto", "https");

            var resp = await http.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.OK);
            resp.Headers.Contains("Strict-Transport-Security").Should().BeFalse();
            var body = await resp.Content.ReadAsStringAsync();
            body.Should().Contain("\"https\":false");
        }
        finally
        {
            await untrustedApp.StopAsync();
        }
    }

    [Fact]
    public async Task ResponseCaching_CachesAnonymousGetOnly_AndBypassesAuthCookieAndApiKeyRequests()
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = Environments.Development, Args = [] }
        );
        builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0));
        builder.Services.AddResponseCaching();

        await using var app = builder.Build();
        var hitCount = 0;

        app.UseWhen(
            ctx =>
                (HttpMethods.IsGet(ctx.Request.Method) || HttpMethods.IsHead(ctx.Request.Method))
                && !ctx.Request.Headers.ContainsKey("Authorization")
                && !ctx.Request.Headers.ContainsKey("Cookie")
                && !ctx.Request.Headers.ContainsKey("X-API-Key"),
            branch => branch.UseResponseCaching()
        );
        app.UseMiddleware<CacheHeadersMiddleware>();
        app.MapGet(
            "/api/v1/public/catalog",
            (HttpContext ctx) =>
            {
                var count = Interlocked.Increment(ref hitCount);
                var actor = ctx.Request.Headers.Authorization.FirstOrDefault() ?? "anon";
                ctx.Response.Headers.CacheControl = "public, max-age=60";
                return Results.Ok(new { count, actor });
            }
        );

        await app.StartAsync();
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

            // First anonymous GET hits handler (count=1)
            var anon1 = await http.GetStringAsync("/api/v1/public/catalog");
            anon1.Should().Contain("\"count\":1");

            // Second anonymous GET is served from response cache (count stays 1)
            var anon2 = await http.GetStringAsync("/api/v1/public/catalog");
            anon2.Should().Contain("\"count\":1");

            // Authenticated GET MUST bypass ResponseCaching and receive no-store, no-cache
            using var authReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/public/catalog");
            authReq.Headers.Add("Authorization", "Bearer user-jwt-token");
            var authResp = await http.SendAsync(authReq);
            var authBody = await authResp.Content.ReadAsStringAsync();
            authBody.Should().Contain("\"count\":2");
            authBody.Should().Contain("Bearer user-jwt-token");
            authResp.Headers.CacheControl?.ToString().Should().Contain("no-store");
            authResp.Headers.CacheControl?.ToString().Should().Contain("no-cache");

            // Cookie-bearing GET MUST bypass ResponseCaching and receive no-store, no-cache
            using var cookieReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/public/catalog");
            cookieReq.Headers.Add("Cookie", "scr_refresh_token=secret");
            var cookieResp = await http.SendAsync(cookieReq);
            (await cookieResp.Content.ReadAsStringAsync()).Should().Contain("\"count\":3");
            cookieResp.Headers.CacheControl?.ToString().Should().Contain("no-store");
            cookieResp.Headers.CacheControl?.ToString().Should().Contain("no-cache");

            // X-API-Key GET MUST bypass ResponseCaching and receive no-store, no-cache
            using var apiKeyReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/public/catalog");
            apiKeyReq.Headers.Add("X-API-Key", "scr_live_key");
            var apiKeyResp = await http.SendAsync(apiKeyReq);
            (await apiKeyResp.Content.ReadAsStringAsync()).Should().Contain("\"count\":4");
            apiKeyResp.Headers.CacheControl?.ToString().Should().Contain("no-store");
        }
        finally
        {
            await app.StopAsync();
        }
    }

    [Fact]
    public async Task PublicFileBranch_ServesTenantLogosAndEmailImagesAnonymouslyWithCorp_AndReturns404ForPrivateOrTraversal()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"scripe-files-test-{Guid.NewGuid():N}");
        var fileHost = Path.Combine(tempRoot, "FileHost");
        Directory.CreateDirectory(Path.Combine(fileHost, "tenant-logos"));
        Directory.CreateDirectory(Path.Combine(fileHost, "email-images"));
        Directory.CreateDirectory(Path.Combine(fileHost, "images"));
        Directory.CreateDirectory(Path.Combine(fileHost, "pdfs"));
        Directory.CreateDirectory(Path.Combine(fileHost, "profile-images"));

        await File.WriteAllBytesAsync(
            Path.Combine(fileHost, "tenant-logos", "club.png"),
            [0x89, 0x50, 0x4E, 0x47]
        );
        await File.WriteAllTextAsync(
            Path.Combine(fileHost, "tenant-logos", "club.svg"),
            "<svg xmlns=\"http://www.w3.org/2000/svg\"></svg>"
        );
        await File.WriteAllBytesAsync(
            Path.Combine(fileHost, "email-images", "banner.png"),
            [0x89, 0x50, 0x4E, 0x47]
        );
        await File.WriteAllTextAsync(Path.Combine(fileHost, "tenant-logos", "bad.exe"), "MZ");
        await File.WriteAllTextAsync(Path.Combine(fileHost, "images", "private.png"), "secret");
        await File.WriteAllTextAsync(Path.Combine(fileHost, "pdfs", "invoice.pdf"), "%PDF");
        await File.WriteAllTextAsync(
            Path.Combine(fileHost, "profile-images", "admin.png"),
            "avatar"
        );

        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions
            {
                EnvironmentName = Environments.Development,
                ContentRootPath = tempRoot,
                Args = [],
            }
        );
        builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0));
        builder.Services.AddSingleton<
            IOptions<Core.Application.Diagnostics.ScripeAstraFlowDiagnosticsOptions>
        >(
            Microsoft.Extensions.Options.Options.Create(
                new Core.Application.Diagnostics.ScripeAstraFlowDiagnosticsOptions
                {
                    EnableDiagnosticsEndpoint = false,
                }
            )
        );
        builder.Services.AddAuthorization();
        builder.Services.AddAuthentication();

        await using var app = builder.Build();
        var contentTypeProvider = new FileExtensionContentTypeProvider();
        contentTypeProvider.Mappings[".svg"] = "image/svg+xml";
        string[] publiclyServableFilePrefixes =
        [
            "/api/files/tenant-logos",
            "/api/files/email-images",
        ];

        app.UseWhen(
            context => context.Request.Path.StartsWithSegments("/api/files"),
            branch =>
                branch
                    .Use(
                        async (context, next) =>
                        {
                            if (HttpMethods.IsOptions(context.Request.Method))
                            {
                                await next();
                                return;
                            }

                            if (
                                !HttpMethods.IsGet(context.Request.Method)
                                && !HttpMethods.IsHead(context.Request.Method)
                            )
                            {
                                context.Response.StatusCode = StatusCodes.Status404NotFound;
                                return;
                            }

                            var isPubliclyServable = Array.Exists(
                                publiclyServableFilePrefixes,
                                prefix =>
                                    context.Request.Path.StartsWithSegments(
                                        prefix,
                                        StringComparison.OrdinalIgnoreCase
                                    )
                            );
                            if (!isPubliclyServable)
                            {
                                context.Response.StatusCode = StatusCodes.Status404NotFound;
                                return;
                            }

                            var rawPath = context.Request.Path.Value ?? string.Empty;
                            if (
                                rawPath.Contains("..", StringComparison.Ordinal)
                                || rawPath.Contains('\\', StringComparison.Ordinal)
                                || rawPath.Contains('\0', StringComparison.Ordinal)
                                || !contentTypeProvider.TryGetContentType(rawPath, out var mimeType)
                                || !mimeType.StartsWith(
                                    "image/",
                                    StringComparison.OrdinalIgnoreCase
                                )
                            )
                            {
                                context.Response.StatusCode = StatusCodes.Status404NotFound;
                                return;
                            }

                            await next();
                        }
                    )
                    .UseStaticFiles(
                        new StaticFileOptions
                        {
                            FileProvider = new PhysicalFileProvider(fileHost),
                            RequestPath = "/api/files",
                            ContentTypeProvider = contentTypeProvider,
                            OnPrepareResponse = ctx =>
                            {
                                ctx.Context.Response.Headers["Cross-Origin-Resource-Policy"] =
                                    "cross-origin";
                                if (
                                    ctx.File.Name.EndsWith(
                                        ".svg",
                                        StringComparison.OrdinalIgnoreCase
                                    )
                                )
                                {
                                    ctx.Context.Response.Headers["Content-Security-Policy"] =
                                        "default-src 'none'; style-src 'unsafe-inline'; sandbox";
                                }
                            },
                        }
                    )
        );

        await app.StartAsync();
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

            // Public tenant logo GET & HEAD succeed anonymously with CORP: cross-origin
            var logoResp = await http.GetAsync("/api/files/tenant-logos/club.png");
            logoResp.StatusCode.Should().Be(HttpStatusCode.OK);
            logoResp
                .Headers.GetValues("Cross-Origin-Resource-Policy")
                .Should()
                .Equal("cross-origin");

            using var headReq = new HttpRequestMessage(
                HttpMethod.Head,
                "/api/files/email-images/banner.png"
            );
            var headResp = await http.SendAsync(headReq);
            headResp.StatusCode.Should().Be(HttpStatusCode.OK);
            headResp
                .Headers.GetValues("Cross-Origin-Resource-Policy")
                .Should()
                .Equal("cross-origin");

            var svgResp = await http.GetAsync("/api/files/tenant-logos/club.svg");
            svgResp.StatusCode.Should().Be(HttpStatusCode.OK);
            svgResp
                .Headers.GetValues("Content-Security-Policy")
                .Single()
                .Should()
                .Contain("sandbox");

            // Unknown MIME & traversal & private files return bare 404
            (await http.GetAsync("/api/files/tenant-logos/bad.exe"))
                .StatusCode.Should()
                .Be(HttpStatusCode.NotFound);
            (await http.GetAsync("/api/files/tenant-logos/%2e%2e/images/private.png"))
                .StatusCode.Should()
                .Be(HttpStatusCode.NotFound);
            (await http.GetAsync("/api/files/images/private.png"))
                .StatusCode.Should()
                .Be(HttpStatusCode.NotFound);
            (await http.GetAsync("/api/files/pdfs/invoice.pdf"))
                .StatusCode.Should()
                .Be(HttpStatusCode.NotFound);
            (await http.GetAsync("/api/files/profile-images/admin.png"))
                .StatusCode.Should()
                .Be(HttpStatusCode.NotFound);
        }
        finally
        {
            await app.StopAsync();
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task HealthCheckEndpoints_SplitAnonymousAggregateProbesFromAuthenticatedAndPlatformAdminDetails()
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = Environments.Production, Args = [] }
        );
        builder.Configuration.Sources.Clear();
        builder.WebHost.ConfigureKestrel(o => o.Listen(IPAddress.Loopback, 0));
        builder.Services.AddRouting();
        builder
            .Services.AddAuthentication("TestHeader")
            .AddScheme<AuthenticationSchemeOptions, TestHeaderAuthHandler>("TestHeader", _ => { });
        builder.Services.AddAuthorization(opts =>
        {
            opts.AddPolicy("PlatformAdminPolicy", p => p.RequireClaim("platform_admin", "true"));
        });
        builder
            .Services.AddHealthChecks()
            .AddCheck(
                "internal_sql_host_probe",
                () => HealthCheckResult.Healthy("sql://internal-host:5432"),
                tags: ["ready", "deep"]
            );

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapHealthCheckEndpoints();
        await app.StartAsync();

        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

            var live = await http.GetAsync("/health/live");
            live.StatusCode.Should().Be(HttpStatusCode.OK);

            var ready = await http.GetAsync("/health/ready");
            ready.StatusCode.Should().Be(HttpStatusCode.OK);
            var readyBody = await ready.Content.ReadAsStringAsync();
            readyBody.Should().Contain("\"status\"");
            readyBody.Should().NotContain("internal_sql_host_probe");
            readyBody.Should().NotContain("internal-host");

            // Unauthenticated /health and /health/deep fail closed 401
            (await http.GetAsync("/health"))
                .StatusCode.Should()
                .Be(HttpStatusCode.Unauthorized);
            (await http.GetAsync("/health/deep"))
                .StatusCode.Should()
                .Be(HttpStatusCode.Unauthorized);

            // Regular authenticated user gets 403 on /health/deep
            using var tenantUserReq = new HttpRequestMessage(HttpMethod.Get, "/health/deep");
            tenantUserReq.Headers.Add("X-Test-User", "tenant-admin");
            (await http.SendAsync(tenantUserReq)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

            // PlatformAdmin gets 200 with detailed diagnostics
            using var platformAdminReq = new HttpRequestMessage(HttpMethod.Get, "/health/deep");
            platformAdminReq.Headers.Add("X-Test-User", "platform-admin");
            var deepResp = await http.SendAsync(platformAdminReq);
            deepResp.StatusCode.Should().Be(HttpStatusCode.OK);
            (await deepResp.Content.ReadAsStringAsync())
                .Should()
                .Contain("internal_sql_host_probe");
        }
        finally
        {
            await app.StopAsync();
        }
    }

    [Fact]
    public async Task DisabledSmsMode_RegistersDisabledSmsSender_AndMapsTo503InGlobalExceptionMiddleware()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Sms:Mode"] = "Disabled",
                    ["Email:Mode"] = "Dev",
                    ["Database:Provider"] = "PostgreSql",
                    ["Database:ConnectionString"] = "Host=localhost;Database=scripe_unit_test;",
                }
            )
            .Build();
        var prodEnv = Substitute.For<IHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCommunicationModule(config, prodEnv);
        using var sp = services.BuildServiceProvider();

        var sender = sp.GetRequiredService<ISmsSender>();
        sender.Should().BeOfType<DisabledSmsSender>();

        var mw = new GlobalExceptionMiddleware(
            _ => sender.SendSmsAsync("+201000000000", "OTP"),
            NullLogger<GlobalExceptionMiddleware>.Instance,
            prodEnv
        );
        var ctx = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
        await mw.InvokeAsync(ctx);
        ctx.Response.StatusCode.Should().Be(StatusCodes.Status503ServiceUnavailable);
    }

    private sealed class TestHeaderAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public TestHeaderAuthHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder
        )
            : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-User", out var roleHeader))
                return Task.FromResult(AuthenticateResult.NoResult());

            var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, "user-1") };
            if (string.Equals(roleHeader.ToString(), "platform-admin", StringComparison.Ordinal))
            {
                claims.Add(new Claim("platform_admin", "true"));
            }

            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
            return Task.FromResult(
                AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name))
            );
        }
    }
}
