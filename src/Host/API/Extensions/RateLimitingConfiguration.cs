using System.Net;
using System.Threading.RateLimiting;
using API.Middleware;
using API.Security;
using Core.Application.Abstractions;
using Core.Infrastructure.Services;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using StackExchange.Redis;

namespace API.Extensions;

/// <summary>
/// Rate limiting configuration extension methods registering the per-IP global DDoS ceiling,
/// distributed Redis-backed tiered endpoint policies, and verified proxy/relay client IP partitioning.
/// </summary>
public static partial class RateLimitingConfiguration
{
    /// <summary>
    /// Adds rate limiting services, distributed counter store, and named endpoint policies to the DI container.
    /// </summary>
    public static IServiceCollection AddRateLimitingConfiguration(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var rateLimitingSection = configuration.GetSection(RateLimitingSettings.SectionName);
        services.Configure<RateLimitingSettings>(rateLimitingSection);

        var settings = rateLimitingSection.Get<RateLimitingSettings>()
            ?? new RateLimitingSettings();

        services.TryAddSingleton(TimeProvider.System);
        services.Configure<Integrations.Application.Abstractions.ApiKeyRuntimeOptions>(
            configuration.GetSection(Integrations.Application.Abstractions.ApiKeyRuntimeOptions.SectionName)
        );
        services.TryAddSingleton<Integrations.Application.Abstractions.IApiKeyHostEnvironmentResolver>(
            sp => new ApiKeyHostEnvironmentResolver(
                sp.GetService<IHostEnvironment>(),
                sp.GetService<
                    Microsoft.Extensions.Options.IOptions<Integrations.Application.Abstractions.ApiKeyRuntimeOptions>
                >()
            )
        );
        services.TryAddSingleton<IApiKeyCounterStore>(sp =>
        {
            var timeProvider = sp.GetService<TimeProvider>() ?? TimeProvider.System;
            var multiplexer = sp.GetService<IConnectionMultiplexer>();
            var loggerFactory = sp.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance;
            var cacheSettings = sp.GetService<
                Microsoft.Extensions.Options.IOptions<Core.Infrastructure.Settings.CacheSettings>
            >();

            if (multiplexer is not null)
            {
                return new RedisApiKeyCounterStore(
                    multiplexer,
                    loggerFactory.CreateLogger<RedisApiKeyCounterStore>(),
                    settings.FailClosedWhenStoreUnavailable,
                    cacheSettings?.Value?.InstanceName ?? "app:"
                );
            }

            var env = sp.GetService<IHostEnvironment>();
            if (env?.IsProduction() == true && settings.FailClosedWhenStoreUnavailable)
            {
                var logger = loggerFactory.CreateLogger(
                    typeof(RateLimitingConfiguration).FullName!
                );
                logger.LogError(
                    "RateLimiting: IConnectionMultiplexer is not registered in Production with FailClosedWhenStoreUnavailable=true; registering FailClosedApiKeyCounterStore."
                );
                return new FailClosedApiKeyCounterStore();
            }

            return new InMemoryApiKeyCounterStore(timeProvider);
        });

        if (!settings.Enabled)
        {
            return services;
        }
        services.TryAddSingleton<IRateLimitCounterStore>(sp =>
        {
            var timeProvider = sp.GetService<TimeProvider>() ?? TimeProvider.System;
            var multiplexer = sp.GetService<IConnectionMultiplexer>();
            var loggerFactory = sp.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance;

            if (multiplexer is not null)
            {
                return new RedisRateLimitCounterStore(
                    multiplexer,
                    loggerFactory.CreateLogger<RedisRateLimitCounterStore>(),
                    settings.FailClosedWhenStoreUnavailable,
                    timeProvider
                );
            }

            var env = sp.GetService<IHostEnvironment>();
            if (env?.IsProduction() == true)
            {
                var logger = loggerFactory.CreateLogger(
                    typeof(RateLimitingConfiguration).FullName!
                );
                logger.LogWarning(
                    "RateLimiting: IConnectionMultiplexer is not registered in Production; falling back to process-local InMemoryRateLimitCounterStore."
                );
            }

            return new InMemoryRateLimitCounterStore(timeProvider);
        });

        services.AddRateLimiter();
        services
            .AddOptions<RateLimiterOptions>()
            .Configure<IServiceProvider>(
                (options, sp) =>
                {
                    var store = sp.GetRequiredService<IRateLimitCounterStore>();
                    var timeProvider = sp.GetService<TimeProvider>();
                    ConfigureRateLimiterOptions(options, settings, store, timeProvider);
                }
            );

        return services;
    }

    private static void ConfigureRateLimiterOptions(
        RateLimiterOptions options,
        RateLimitingSettings settings,
        IRateLimitCounterStore store,
        TimeProvider? timeProvider = null
    )
    {
        var globalPermitLimit = Math.Max(1, settings.GlobalLimit);
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        {
            var clientIp = ResolveClientIp(context);
            return CreateDistributedPartition(
                store,
                $"global:{clientIp}",
                globalPermitLimit,
                TimeSpan.FromMinutes(1),
                slidingWindow: false,
                timeProvider
            );
        });

        options.AddPolicy("Global", context =>
        {
            var clientIp = ResolveClientIp(context);
            return CreateDistributedPartition(
                store,
                $"global-policy:{clientIp}",
                globalPermitLimit,
                TimeSpan.FromMinutes(1),
                slidingWindow: false
            );
        });

        options.AddPolicy("PerIp", context =>
        {
            var clientIp = ResolveClientIp(context);
            return CreateDistributedPartition(
                store,
                $"per-ip:{clientIp}",
                settings.PerIpLimit,
                TimeSpan.FromMinutes(1),
                slidingWindow: false
            );
        });

        options.AddPolicy("Login", context =>
        {
            var clientIp = ResolveClientIp(context);
            return CreateDistributedPartition(
                store,
                $"login:{clientIp}",
                settings.LoginLimit,
                TimeSpan.FromMinutes(5),
                slidingWindow: false
            );
        });

        options.AddPolicy("read-api", context =>
        {
            var userId = GetPartitionKey(context);
            return CreateDistributedPartition(
                store,
                $"read:{userId}",
                settings.ReadLimit,
                TimeSpan.FromMinutes(1),
                slidingWindow: true
            );
        });

        options.AddPolicy("mutation-api", context =>
        {
            var userId = GetPartitionKey(context);
            return CreateDistributedPartition(
                store,
                $"mutation:{userId}",
                settings.MutationLimit,
                TimeSpan.FromMinutes(1),
                slidingWindow: true
            );
        });

        options.AddPolicy("per-user", context =>
        {
            var userId = GetPartitionKey(context);
            return CreateDistributedPartition(
                store,
                $"user:{userId}",
                settings.PerUserLimit,
                TimeSpan.FromMinutes(1),
                slidingWindow: true
            );
        });

        options.AddPolicy("export-heavy", context =>
        {
            var userId = GetPartitionKey(context);
            return CreateDistributedPartition(
                store,
                $"export:{userId}",
                settings.ExportHeavyLimit,
                TimeSpan.FromMinutes(1),
                slidingWindow: false
            );
        });

        options.AddPolicy("webhook", context =>
        {
            var clientIp = ResolveClientIp(context);
            return CreateDistributedPartition(
                store,
                $"webhook:{clientIp}",
                settings.WebhookLimit,
                TimeSpan.FromMinutes(1),
                slidingWindow: true
            );
        });

        RegisterAuthRateLimitPolicies(options, settings, store, timeProvider);

        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = RefreshTokenRateLimitHelper.HandleRejectedAsync;
    }

    private static RateLimitPartition<string> CreateDistributedPartition(
        IRateLimitCounterStore store,
        string partitionKey,
        int permitLimit,
        TimeSpan window,
        bool slidingWindow,
        TimeProvider? timeProvider = null
    ) =>
        new(partitionKey, key => new DistributedStoreRateLimiter(
            store,
            key,
            permitLimit,
            window,
            slidingWindow,
            timeProvider
        ));

    /// <summary>
    /// Enables rate limiting middleware in the application pipeline when <see cref="RateLimitingSettings.Enabled"/> is true.
    /// </summary>
    public static IApplicationBuilder UseRateLimitingConfiguration(
        this IApplicationBuilder app,
        IConfiguration configuration
    )
    {
        var settings = configuration
            .GetSection(RateLimitingSettings.SectionName)
            .Get<RateLimitingSettings>()
            ?? new RateLimitingSettings();

        if (settings.Enabled)
        {
            app.UseRateLimiter();
        }

        return app;
    }

    /// <summary>
    /// Resolves the rate-limit client IP partition key, honoring:
    /// <list type="number">
    /// <item><c>X-Scripe-Session-Relay-Client-Ip</c> strictly when <see cref="SessionRelayAuthenticator"/> has HMAC-authenticated the request.</item>
    /// <item><c>CF-Connecting-IP</c> strictly when <see cref="CloudflareOriginContextExtensions.IsCloudflareOriginVerified"/> is true and the value parses as a valid IP address.</item>
    /// <item><see cref="ConnectionInfo.RemoteIpAddress"/> populated by <c>ForwardedHeadersMiddleware</c>.</item>
    /// </list>
    /// </summary>
    public static string ResolveClientIp(HttpContext context)
    {
        if (
            context.Items.TryGetValue(
                SessionRelayAuthenticator.AuthenticatedContextKey,
                out var authFlag
            )
            && authFlag is true
            && context.Request.Headers.TryGetValue(
                SessionRelayAuthenticator.ClientIpHeader,
                out var relayClientIp
            )
        )
        {
            var trimmed = relayClientIp.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(trimmed))
            {
                return trimmed;
            }
        }

        if (
            context.IsCloudflareOriginVerified()
            && context.Request.Headers.TryGetValue("CF-Connecting-IP", out var cfConnectingIp)
        )
        {
            var trimmedCf = cfConnectingIp.FirstOrDefault()?.Trim();
            if (
                !string.IsNullOrWhiteSpace(trimmedCf)
                && IPAddress.TryParse(trimmedCf, out var parsedIp)
            )
            {
                return parsedIp.ToString();
            }
        }

        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    private static string GetPartitionKey(HttpContext context) =>
        context.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
        ?? context.User?.FindFirst("sub")?.Value
        ?? ResolveClientIp(context);
}
