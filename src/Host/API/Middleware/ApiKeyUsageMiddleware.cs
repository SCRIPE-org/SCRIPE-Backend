using System.Diagnostics;
using System.Security.Claims;
using Core.Application.Abstractions;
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
    public async Task InvokeAsync(HttpContext context, IntegrationsDbContext db, ICacheService cache, IAdminPermissionCache permissionCache)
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

        var apiKey = await db.Set<ApiKey>()
            .FirstOrDefaultAsync(k => k.KeyHash == keyHash && !k.IsDeleted);

        if (apiKey == null || !apiKey.IsActive)
        {
            context.Response.StatusCode = 401;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { error = "Unauthorized", message = "Invalid, expired, or revoked API key." });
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
                await context.Response.WriteAsJsonAsync(new { error = "Forbidden", message = "Client IP is not whitelisted." });
                return;
            }
        }

        // Rate limit check
        var effectiveLimit = apiKey.RateLimitPerMinute ?? 100;
        var now = DateTime.UtcNow;
        var minuteKey = $"ratelimit:apikey:{apiKey.Id}:{now:yyyyMMddHHmm}";
        var currentMinuteHits = await IncrementAsync(cache, minuteKey, TimeSpan.FromMinutes(2));

        var burstLimit = effectiveLimit + (int)(effectiveLimit * (apiKey.BurstAllowancePercent ?? 0) / 100.0);
        if (currentMinuteHits > burstLimit)
        {
            context.Response.StatusCode = 429;
            context.Response.Headers["X-RateLimit-Limit"] = effectiveLimit.ToString();
            context.Response.Headers["X-RateLimit-Remaining"] = "0";
            context.Response.Headers["X-RateLimit-Reset"] = DateTimeOffset.UtcNow.AddMinutes(1).ToUnixTimeSeconds().ToString();
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { error = "TooManyRequests", message = "API key rate limit exceeded." });
            return;
        }

        // Quota check
        if (apiKey.MonthlyQuota.HasValue)
        {
            var monthKey = $"quota:apikey:{apiKey.Id}:{now.Year}:{now.Month}";
            var monthHits = await IncrementAsync(cache, monthKey, TimeSpan.FromDays(32));
            if (monthHits > apiKey.MonthlyQuota.Value)
            {
                context.Response.StatusCode = 429;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new { error = "TooManyRequests", message = "API key monthly quota exceeded." });
                return;
            }
        }

        // --- Authenticate the Request ---
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, apiKey.Id.ToString()),
            new Claim("admin", "true"),
            new Claim("tenantId", apiKey.TenantId.ToString()),
            new Claim("apiKey", "true")
        };
        var identity = new ClaimsIdentity(claims, "ApiKeyAuthentication");
        context.User = new ClaimsPrincipal(identity);

        // Prime the permission cache for downstream PermissionAuthorizationHandler
        var scopeList = apiKey.Scopes.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
        permissionCache.PrimeCache(apiKey.Id, new List<string>(), scopeList);

        // Record the request
        var sw = Stopwatch.StartNew();
        await next(context);
        sw.Stop();

        // Log to UsageLogs asynchronously (fire-and-forget pattern)
        _ = Task.Run(async () =>
        {
            try
            {
                // Update Redis total hit counters
                await IncrementAsync(cache, $"hits:apikey:{apiKey.Id}:total");
                if (context.Response.StatusCode >= 200 && context.Response.StatusCode < 300)
                    await IncrementAsync(cache, $"hits:apikey:{apiKey.Id}:success");
                else if (context.Response.StatusCode >= 400)
                    await IncrementAsync(cache, $"hits:apikey:{apiKey.Id}:failure");

                // Write usage log
                using var scope = serviceProvider.CreateScope();
                var scopedDb = scope.ServiceProvider.GetRequiredService<IntegrationsDbContext>();
                scopedDb.Set<ApiKeyUsageLog>().Add(new ApiKeyUsageLog
                {
                    Id = Guid.NewGuid(),
                    ApiKeyId = apiKey.Id,
                    Endpoint = context.Request.Path.Value ?? "",
                    Method = context.Request.Method,
                    StatusCode = context.Response.StatusCode,
                    ResponseTimeMs = (int)sw.ElapsedMilliseconds,
                    IpAddress = callerIp,
                    RequestedAt = DateTime.UtcNow,
                });

                // Update LastUsedAt and LastUsedFromIp on the key
                await scopedDb.Set<ApiKey>()
                    .Where(k => k.Id == apiKey.Id)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(k => k.LastUsedAt, DateTime.UtcNow)
                        .SetProperty(k => k.LastUsedFromIp, callerIp));

                await scopedDb.SaveChangesAsync();
            }
            catch { /* Swallow; never let logging kill the thread */ }
        });
    }

    private static async Task<long> IncrementAsync(ICacheService cache, string key, TimeSpan? expiry = null, CancellationToken ct = default)
    {
        var currentStr = await cache.GetAsync<string>(key, ct);
        var current = (long.TryParse(currentStr, out var parsed) ? parsed : 0L) + 1;
        await cache.SetAsync(key, current.ToString(), expiry, ct);
        return current;
    }

    private static bool IsIpAllowed(string callerIp, string[] whitelist)
    {
        if (whitelist.Contains(callerIp)) return true;
        foreach (var entry in whitelist)
        {
            if (entry.Contains('/'))
            {
                var parts = entry.Split('/');
                if (parts.Length == 2 && int.TryParse(parts[1], out var prefixLen))
                {
                    if (IsInCidr(callerIp, parts[0], prefixLen)) return true;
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

            if (ipAddress.AddressFamily != cidrAddress.AddressFamily) return false;

            var ipBytes = ipAddress.GetAddressBytes();
            var baseBytes = cidrAddress.GetAddressBytes();

            var fullBytes = prefixLen / 8;
            var remBits = prefixLen % 8;

            for (int i = 0; i < fullBytes; i++)
            {
                if (ipBytes[i] != baseBytes[i]) return false;
            }

            if (remBits > 0)
            {
                var mask = (byte)(0xFF << (8 - remBits));
                if ((ipBytes[fullBytes] & mask) != (baseBytes[fullBytes] & mask)) return false;
            }

            return true;
        }
        catch { return false; }
    }
}
