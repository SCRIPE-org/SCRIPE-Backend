using System.Diagnostics;
using System.Security.Claims;
using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Integrations.Domain.Entities;
using Integrations.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace API.Middleware;

/// <summary>
/// Records usage for API key authenticated requests.
/// Writes to ApiKeyUsageLogs + updates Redis rate/quota counters atomically.
/// Only runs for requests authenticated via API key (X-API-Key header present).
/// </summary>
public class ApiKeyUsageMiddleware(RequestDelegate next, IServiceProvider serviceProvider)
{
    private static readonly System.Threading.SemaphoreSlim _incrementLock = new(1, 1);

    public async Task InvokeAsync(
        HttpContext context,
        IntegrationsDbContext db,
        ICacheService cache,
        IAdminPermissionCache permissionCache
    )
    {
        var apiKeyHeader = context.Request.Headers["X-API-Key"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(apiKeyHeader))
        {
            await next(context);
            return;
        }

        // Resolve key by hash lookup
        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var hashedBytes = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(apiKeyHeader));
        var keyHash = Convert.ToBase64String(hashedBytes);

        var rlsElevation = context.RequestServices?.GetService<IRlsElevationScope>();

        ApiKey? apiKey;
        using (
            rlsElevation?.Begin(
                RlsElevationReason.PreAuthLookup,
                "ApiKeyUsageMiddleware.ResolveApiKeyByHash"
            )
        )
        {
            apiKey = await db.Set<ApiKey>()
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(k => k.KeyHash == keyHash && !k.IsDeleted);
        }

        if (apiKey == null || !apiKey.IsCurrentlyActive)
        {
            context.Response.StatusCode = 401;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(
                new { error = "Unauthorized", message = "Invalid, expired, or revoked API key." }
            );
            return;
        }

        // IP Whitelist check
        var callerIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        if (!string.IsNullOrWhiteSpace(apiKey.IpWhitelist))
        {
            var whitelist = apiKey.IpWhitelist.Split(",").Select(s => s.Trim()).ToArray();
            if (!IsIpAllowed(callerIp, whitelist))
            {
                context.Response.StatusCode = 403;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(
                    new { error = "Forbidden", message = "Client IP is not whitelisted." }
                );
                return;
            }
        }

        // Rate limit check
        var effectiveLimit = apiKey.RateLimitPerMinute ?? 100;
        var now = DateTime.UtcNow;
        var minuteKey = $"ratelimit:apikey:{apiKey.Id}:{now:yyyyMMddHHmm}";
        var currentMinuteHits = await IncrementAsync(cache, minuteKey, TimeSpan.FromMinutes(2));

        var burstLimit =
            effectiveLimit + (int)(effectiveLimit * (apiKey.BurstAllowancePercent ?? 0) / 100.0);
        if (currentMinuteHits > burstLimit)
        {
            var secondsToNextMinute = 60 - now.Second;
            var resetTime = now.AddSeconds(secondsToNextMinute);

            // Log the blocked request
            await LogBlockedRequestAsync(
                context,
                apiKey,
                429,
                0,
                callerIp,
                context.Request.Path.Value ?? "",
                context.Request.Method,
                serviceProvider,
                cache
            );

            context.Response.StatusCode = 429;
            context.Response.Headers.RetryAfter = secondsToNextMinute.ToString();
            context.Response.Headers["X-RateLimit-Limit"] = effectiveLimit.ToString();
            context.Response.Headers["X-RateLimit-Remaining"] = "0";
            context.Response.Headers["X-RateLimit-Reset"] = new DateTimeOffset(resetTime)
                .ToUnixTimeSeconds()
                .ToString();
            context.Response.ContentType = "application/json";

            await context.Response.WriteAsJsonAsync(
                new
                {
                    error = new
                    {
                        code = "RateLimitExceeded",
                        message = $"API key rate limit exceeded. Limit is {effectiveLimit} requests/min.",
                        limit = effectiveLimit,
                        remaining = 0,
                        reset = resetTime.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                    },
                }
            );
            return;
        }

        // Quota check
        if (apiKey.MonthlyQuota.HasValue)
        {
            var monthKey = $"quota:apikey:{apiKey.Id}:{now.Year}:{now.Month}";
            var monthHits = await IncrementAsync(
                cache,
                monthKey,
                async () =>
                {
                    var monthStart = new DateTime(
                        now.Year,
                        now.Month,
                        1,
                        0,
                        0,
                        0,
                        DateTimeKind.Utc
                    );
                    var monthEnd = monthStart.AddMonths(1);
                    using (
                        rlsElevation?.Begin(
                            RlsElevationReason.PreAuthLookup,
                            "ApiKeyUsageMiddleware.CountMonthlyUsage"
                        )
                    )
                    {
                        return await db.Set<ApiKeyUsageLog>()
                            .IgnoreQueryFilters()
                            .Where(l =>
                                l.ApiKeyId == apiKey.Id
                                && l.TenantId == apiKey.TenantId
                                && l.RequestedAt >= monthStart
                                && l.RequestedAt < monthEnd
                            )
                            .CountAsync(context.RequestAborted);
                    }
                },
                TimeSpan.FromDays(32),
                context.RequestAborted
            );

            if (monthHits > apiKey.MonthlyQuota.Value)
            {
                var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
                var nextMonthStart = monthStart.AddMonths(1);
                var secondsToReset = (int)(nextMonthStart - now).TotalSeconds;

                // Log the blocked request
                await LogBlockedRequestAsync(
                    context,
                    apiKey,
                    429,
                    0,
                    callerIp,
                    context.Request.Path.Value ?? "",
                    context.Request.Method,
                    serviceProvider,
                    cache
                );

                context.Response.StatusCode = 429;
                context.Response.Headers.RetryAfter = secondsToReset.ToString();
                context.Response.Headers["X-Quota-Limit"] = apiKey.MonthlyQuota.Value.ToString();
                context.Response.Headers["X-Quota-Remaining"] = "0";
                context.Response.Headers["X-Quota-Reset"] = new DateTimeOffset(nextMonthStart)
                    .ToUnixTimeSeconds()
                    .ToString();
                context.Response.ContentType = "application/json";

                await context.Response.WriteAsJsonAsync(
                    new
                    {
                        error = new
                        {
                            code = "QuotaExceeded",
                            message = $"API key monthly quota exceeded. Limit is {apiKey.MonthlyQuota.Value} requests/month.",
                            limit = apiKey.MonthlyQuota.Value,
                            remaining = 0,
                            reset = nextMonthStart.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                        },
                    },
                    context.RequestAborted
                );
                return;
            }
        }

        // --- Authenticate the Request ---
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, apiKey.Id.ToString()),
            new Claim("admin", "true"),
            new Claim("tenantId", apiKey.TenantId.ToString()),
            new Claim("apiKey", "true"),
            new Claim("auth_method", "api_key"),
        };
        var identity = new ClaimsIdentity(claims, "ApiKeyAuthentication");
        context.User = new ClaimsPrincipal(identity);

        // Prime the permission cache for downstream PermissionAuthorizationHandler
        var scopeList = apiKey
            .Scopes.Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            )
            .ToList();
        permissionCache.PrimeCache(apiKey.Id, new List<string>(), scopeList);

        // Record the request
        var sw = Stopwatch.StartNew();
        await next(context);
        sw.Stop();

        // Capture HttpContext properties synchronously before fire-and-forget background task
        var responseStatusCode = context.Response.StatusCode;
        var requestPath = context.Request.Path.Value ?? "";
        var requestMethod = context.Request.Method;

        // Log to UsageLogs asynchronously (fire-and-forget pattern)
        _ = Task.Run(async () =>
        {
            try
            {
                using var scope = serviceProvider.CreateScope();
                var scopedDb = scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
                var scopedElevation = scope.ServiceProvider.GetService<IRlsElevationScope>();
                using var _ = scopedElevation?.Begin(
                    RlsElevationReason.BackgroundJob,
                    "ApiKeyUsageMiddleware.RecordUsage"
                );

                // Update Redis total hit counters (initializing from DB baseline on cache miss)
                await IncrementAsync(cache, $"hits:apikey:{apiKey.Id}:total", apiKey.TotalHits);
                if (responseStatusCode >= 200 && responseStatusCode < 300)
                {
                    await IncrementAsync(
                        cache,
                        $"hits:apikey:{apiKey.Id}:success",
                        apiKey.TotalSuccessHits
                    );
                }
                else if (responseStatusCode >= 400)
                {
                    await IncrementAsync(
                        cache,
                        $"hits:apikey:{apiKey.Id}:failure",
                        apiKey.TotalFailureHits
                    );
                    if (responseStatusCode == 429)
                    {
                        await IncrementAsync(cache, $"hits:apikey:{apiKey.Id}:blocked", async () =>
                        {
                            return await scopedDb
                                .Set<ApiKeyUsageLog>()
                                .IgnoreQueryFilters()
                                .Where(l =>
                                    l.ApiKeyId == apiKey.Id
                                    && l.TenantId == apiKey.TenantId
                                    && l.StatusCode == 429
                                )
                                .CountAsync();
                        });
                    }
                }

                // Write usage log
                scopedDb
                    .Set<ApiKeyUsageLog>()
                    .Add(
                        new ApiKeyUsageLog
                        {
                            Id = Guid.NewGuid(),
                            ApiKeyId = apiKey.Id,
                            TenantId = apiKey.TenantId,
                            Endpoint = requestPath,
                            Method = requestMethod,
                            StatusCode = responseStatusCode,
                            ResponseTimeMs = (int)sw.ElapsedMilliseconds,
                            IpAddress = callerIp,
                            RequestedAt = DateTime.UtcNow,
                        }
                    );

                // Update LastUsedAt and LastUsedFromIp on the key
                await scopedDb
                    .Set<ApiKey>()
                    .IgnoreQueryFilters()
                    .Where(k => k.Id == apiKey.Id)
                    .ExecuteUpdateAsync(s =>
                        s.SetProperty(k => k.LastUsedAt, DateTime.UtcNow)
                            .SetProperty(k => k.LastUsedFromIp, callerIp)
                    );

                await scopedDb.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                try
                {
                    var logger =
                        serviceProvider.GetService<Microsoft.Extensions.Logging.ILogger<ApiKeyUsageMiddleware>>();
                    logger?.LogError(ex, "Failed to log API key usage in background task");
                }
                catch
                { /* Double fault protection */
                }
            }
        });
    }

    private static async Task<long> IncrementAsync(
        ICacheService cache,
        string key,
        TimeSpan? expiry = null,
        CancellationToken ct = default
    )
    {
        await _incrementLock.WaitAsync(ct);
        try
        {
            var currentStr = await cache.GetAsync<string>(key, ct);
            var current = (long.TryParse(currentStr, out var parsed) ? parsed : 0L) + 1;
            await cache.SetAsync(key, current.ToString(), expiry, ct);
            return current;
        }
        finally
        {
            _incrementLock.Release();
        }
    }

    private static async Task<long> IncrementAsync(
        ICacheService cache,
        string key,
        long defaultValue,
        TimeSpan? expiry = null,
        CancellationToken ct = default
    )
    {
        await _incrementLock.WaitAsync(ct);
        try
        {
            var currentStr = await cache.GetAsync<string>(key, ct);
            var current = (long.TryParse(currentStr, out var parsed) ? parsed : defaultValue) + 1;
            await cache.SetAsync(key, current.ToString(), expiry, ct);
            return current;
        }
        finally
        {
            _incrementLock.Release();
        }
    }

    private static async Task<long> IncrementAsync(
        ICacheService cache,
        string key,
        Func<Task<long>> defaultValueFactory,
        TimeSpan? expiry = null,
        CancellationToken ct = default
    )
    {
        await _incrementLock.WaitAsync(ct);
        try
        {
            var currentStr = await cache.GetAsync<string>(key, ct);
            if (currentStr == null)
            {
                var defaultValue = await defaultValueFactory();
                var currentVal = defaultValue + 1;
                await cache.SetAsync(key, currentVal.ToString(), expiry, ct);
                return currentVal;
            }
            else
            {
                var current = long.Parse(currentStr) + 1;
                await cache.SetAsync(key, current.ToString(), expiry, ct);
                return current;
            }
        }
        finally
        {
            _incrementLock.Release();
        }
    }

    private static bool IsIpAllowed(string callerIp, string[] whitelist)
    {
        if (whitelist.Contains(callerIp))
            return true;
        foreach (var entry in whitelist)
        {
            if (entry.Contains('/'))
            {
                var parts = entry.Split('/');
                if (parts.Length == 2 && int.TryParse(parts[1], out var prefixLen))
                {
                    if (IsInCidr(callerIp, parts[0], prefixLen))
                        return true;
                }
            }
        }
        return false;
    }

    private static bool IsInCidr(string ip, string cidrBase, int prefixLen)
    {
        try
        {
            var ipAddress = System.Net.IPAddress.Parse(ip);
            var cidrAddress = System.Net.IPAddress.Parse(cidrBase);

            if (ipAddress.AddressFamily != cidrAddress.AddressFamily)
                return false;

            var ipBytes = ipAddress.GetAddressBytes();
            var baseBytes = cidrAddress.GetAddressBytes();

            var fullBytes = prefixLen / 8;
            var remBits = prefixLen % 8;

            for (int i = 0; i < fullBytes; i++)
            {
                if (ipBytes[i] != baseBytes[i])
                    return false;
            }

            if (remBits > 0)
            {
                var mask = (byte)(0xFF << (8 - remBits));
                if ((ipBytes[fullBytes] & mask) != (baseBytes[fullBytes] & mask))
                    return false;
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task LogBlockedRequestAsync(
        HttpContext context,
        ApiKey apiKey,
        int statusCode,
        long elapsedMs,
        string callerIp,
        string requestPath,
        string requestMethod,
        IServiceProvider serviceProvider,
        ICacheService cache
    )
    {
        // Increment hits:apikey:{id}:blocked, total, failure
        await IncrementAsync(cache, $"hits:apikey:{apiKey.Id}:total", apiKey.TotalHits);
        await IncrementAsync(cache, $"hits:apikey:{apiKey.Id}:failure", apiKey.TotalFailureHits);
        await IncrementAsync(cache, $"hits:apikey:{apiKey.Id}:blocked", async () =>
        {
            using var scope = serviceProvider.CreateScope();
            var scopedDb = scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
            var scopedElevation = scope.ServiceProvider.GetService<IRlsElevationScope>();
            using var _ = scopedElevation?.Begin(
                RlsElevationReason.PreAuthLookup,
                "ApiKeyUsageMiddleware.CountBlockedUsage"
            );
            return await scopedDb
                .Set<ApiKeyUsageLog>()
                .IgnoreQueryFilters()
                .Where(l =>
                    l.ApiKeyId == apiKey.Id
                    && l.TenantId == apiKey.TenantId
                    && l.StatusCode == 429
                )
                .CountAsync();
        });

        // Also increment monthly quota hits in cache so that monthHits correctly reflects all attempts
        if (apiKey.MonthlyQuota.HasValue)
        {
            var now = DateTime.UtcNow;
            var monthKey = $"quota:apikey:{apiKey.Id}:{now.Year}:{now.Month}";
            await IncrementAsync(cache, monthKey, TimeSpan.FromDays(32));
        }

        // Fire-and-forget DB logging
        _ = Task.Run(async () =>
        {
            try
            {
                using var scope = serviceProvider.CreateScope();
                var scopedDb = scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
                var scopedElevation = scope.ServiceProvider.GetService<IRlsElevationScope>();
                using var _ = scopedElevation?.Begin(
                    RlsElevationReason.BackgroundJob,
                    "ApiKeyUsageMiddleware.RecordBlockedUsage"
                );

                scopedDb
                    .Set<ApiKeyUsageLog>()
                    .Add(
                        new ApiKeyUsageLog
                        {
                            Id = Guid.NewGuid(),
                            ApiKeyId = apiKey.Id,
                            TenantId = apiKey.TenantId,
                            Endpoint = requestPath,
                            Method = requestMethod,
                            StatusCode = statusCode,
                            ResponseTimeMs = (int)elapsedMs,
                            IpAddress = callerIp,
                            RequestedAt = DateTime.UtcNow,
                        }
                    );

                await scopedDb
                    .Set<ApiKey>()
                    .IgnoreQueryFilters()
                    .Where(k => k.Id == apiKey.Id)
                    .ExecuteUpdateAsync(s =>
                        s.SetProperty(k => k.LastUsedAt, DateTime.UtcNow)
                            .SetProperty(k => k.LastUsedFromIp, callerIp)
                    );

                await scopedDb.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                try
                {
                    var logger =
                        serviceProvider.GetService<Microsoft.Extensions.Logging.ILogger<ApiKeyUsageMiddleware>>();
                    logger?.LogError(ex, "Failed to log blocked API key usage in background task");
                }
                catch { }
            }
        });
    }
}
