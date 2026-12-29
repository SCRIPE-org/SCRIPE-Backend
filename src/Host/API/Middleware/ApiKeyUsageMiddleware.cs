using System.Diagnostics;
using System.Security.Claims;
using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Integrations.Domain.Entities;
using Integrations.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace API.Middleware;

/// <summary>
/// Records usage for API key authenticated requests.
/// Writes to ApiKeyUsageLogs + updates Redis rate/quota counters atomically.
/// Only runs for requests authenticated via API key (X-API-Key header present).
/// </summary>
public class ApiKeyUsageMiddleware(RequestDelegate next, IServiceProvider serviceProvider)
{
    private static readonly System.Threading.SemaphoreSlim _incrementLock = new(1, 1);

    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Headers.TryGetValue("X-API-Key", out var values))
        {
            await next(context);
            return;
        }

        var apiKeyHeader = values.Count == 1 ? values[0] : null;
        if (string.IsNullOrWhiteSpace(apiKeyHeader))
        {
            await WriteErrorResponseAsync(
                context,
                StatusCodes.Status401Unauthorized,
                "Unauthorized",
                "Invalid, expired, or revoked API key."
            );
            return;
        }

        // ASP.NET binds InvokeAsync parameters before the header check. Split hosts
        // without Integrations must still run the normal authorization pipeline.
        var services = context.RequestServices;
        if (
            services.GetService<IntegrationsDbContext>() is not { } db
            || services.GetService<ICacheService>() is not { } cache
            || services.GetService<IUserPermissionCache>() is not { } permissionCache
        )
        {
            await WriteErrorResponseAsync(
                context,
                StatusCodes.Status503ServiceUnavailable,
                Core.Application.Localization.ErrorCodes.ServiceUnavailable,
                "API key verification is unavailable."
            );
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
            await WriteErrorResponseAsync(
                context,
                StatusCodes.Status401Unauthorized,
                "Unauthorized",
                "Invalid, expired, or revoked API key."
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
                await WriteErrorResponseAsync(
                    context,
                    StatusCodes.Status403Forbidden,
                    "Forbidden",
                    "Client IP is not whitelisted."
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

        // --- Resolve & Intersect Creator Principal Security (Fail-Closed) ---
        var requestedScopes = apiKey
            .Scopes.Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            )
            .Where(s =>
                !string.Equals(s, "*", StringComparison.Ordinal)
                && !s.EndsWith(".*", StringComparison.Ordinal)
            )
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (requestedScopes.Count == 0)
        {
            await WriteErrorResponseAsync(
                context,
                StatusCodes.Status403Forbidden,
                "Forbidden",
                "API key has no actionable permission scopes."
            );
            return;
        }

        var (creatorSecurity, failureStatus, failureError, failureMessage) =
            await ResolveCreatorSecurityAsync(context, apiKey, permissionCache);

        if (creatorSecurity is null)
        {
            await WriteErrorResponseAsync(
                context,
                failureStatus ?? StatusCodes.Status401Unauthorized,
                failureError ?? "Unauthorized",
                failureMessage ?? "API key creator principal could not be verified."
            );
            return;
        }

        IReadOnlySet<string> platformOnlyCodes;
        using (
            rlsElevation?.Begin(
                RlsElevationReason.PreAuthLookup,
                "ApiKeyUsageMiddleware.ResolvePlatformOnlyPermissions"
            )
        )
        {
            platformOnlyCodes =
                await permissionCache.GetPlatformOnlyPermissionCodesAsync(context.RequestAborted)
                ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        var creatorPermissionSet = new HashSet<string>(
            creatorSecurity.Permissions,
            StringComparer.OrdinalIgnoreCase
        );

        var effectivePermissions = requestedScopes
            .Where(scope =>
                !platformOnlyCodes.Contains(scope) && creatorPermissionSet.Contains(scope)
            )
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (effectivePermissions.Count == 0)
        {
            await WriteErrorResponseAsync(
                context,
                StatusCodes.Status403Forbidden,
                "Forbidden",
                "API key scopes are not permitted for the creator principal."
            );
            return;
        }

        var effectivePermissionSet = new HashSet<string>(
            effectivePermissions,
            StringComparer.OrdinalIgnoreCase
        );
        var effectiveScopes = creatorSecurity
            .PermissionScopes.Where(kvp => effectivePermissionSet.Contains(kvp.Key))
            .ToDictionary(kvp => kvp.Key, kvp => kvp.Value, StringComparer.OrdinalIgnoreCase);

        var effectiveRestrictedFields = creatorSecurity.RestrictedFields.ToDictionary(
            kvp => kvp.Key,
            kvp => new List<string>(kvp.Value),
            StringComparer.OrdinalIgnoreCase
        );

        var effectiveRoles = creatorSecurity
            .Roles.Where(r =>
                !string.IsNullOrWhiteSpace(r)
                && !string.Equals(r, "SUPER_USER", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(r, "SYSTEM_SUPER_USER", StringComparison.OrdinalIgnoreCase)
            )
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // --- Authenticate the Request ---
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, apiKey.Id.ToString()),
            new Claim("operational_user", "true"),
            new Claim("tenantId", apiKey.TenantId.ToString()),
            new Claim("apiKey", "true"),
            new Claim("auth_method", "api_key"),
        };
        var identity = new ClaimsIdentity(claims, "ApiKeyAuthentication");
        context.User = new ClaimsPrincipal(identity);

        // Prime the permission cache with intersected scopes, creator roles, real FLS, and real scope overrides.
        permissionCache.PrimeCache(
            apiKey.Id,
            effectiveRoles,
            effectivePermissions,
            effectiveRestrictedFields,
            effectiveScopes,
            isSystemProtectedUser: false
        );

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
                        await IncrementAsync(
                            cache,
                            $"hits:apikey:{apiKey.Id}:blocked",
                            async () =>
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
                            }
                        );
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
        await IncrementAsync(
            cache,
            $"hits:apikey:{apiKey.Id}:blocked",
            async () =>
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
            }
        );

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

    private sealed record CreatorSecurityContext(
        IReadOnlyList<string> Roles,
        IReadOnlyCollection<string> Permissions,
        IReadOnlyDictionary<string, List<string>> RestrictedFields,
        IReadOnlyDictionary<string, string> PermissionScopes
    );

    private static async Task<(
        CreatorSecurityContext? Context,
        int? FailureStatus,
        string? FailureError,
        string? FailureMessage
    )> ResolveCreatorSecurityAsync(
        HttpContext context,
        ApiKey apiKey,
        IUserPermissionCache permissionCache
    )
    {
        if (!apiKey.CreatedBy.HasValue || apiKey.CreatedBy.Value == Guid.Empty)
        {
            return (
                null,
                StatusCodes.Status401Unauthorized,
                "Unauthorized",
                "API key is not bound to an active creator principal."
            );
        }

        var creatorId = apiKey.CreatedBy.Value;
        var scopedProvider = context.RequestServices;
        var rlsElevation = scopedProvider.GetService<IRlsElevationScope>();

        using var _ = rlsElevation?.Begin(
            RlsElevationReason.PreAuthLookup,
            "ApiKeyUsageMiddleware.ResolveCreatorSecurity"
        );

        var tenantRepo = scopedProvider.GetService<ITenantRepository>();
        if (
            tenantRepo is not null
            && !await tenantRepo.IsActiveTenantAsync(apiKey.TenantId, context.RequestAborted)
        )
        {
            return (
                null,
                StatusCodes.Status403Forbidden,
                "Forbidden",
                "API key tenant is inactive or suspended."
            );
        }

        var creatorRepository = scopedProvider.GetService<IUserRepository>();
        var securityService = scopedProvider.GetService<IUserSecurityService>();
        if (creatorRepository is not null && securityService is not null)
        {
            var creator = await creatorRepository.GetWithRolesAsync(
                creatorId,
                context.RequestAborted
            );
            if (creator is null || creator.IsDeleted || !creator.IsActive)
            {
                return (
                    null,
                    StatusCodes.Status401Unauthorized,
                    "Unauthorized",
                    "API key creator principal is inactive or missing."
                );
            }

            if (creator.TenantId.HasValue)
            {
                if (creator.TenantId.Value != apiKey.TenantId)
                {
                    return (
                        null,
                        StatusCodes.Status403Forbidden,
                        "Forbidden",
                        "API key creator is not authorized for the target tenant."
                    );
                }

                if (
                    creator.Tenant is null
                    || !creator.Tenant.IsActive
                    || creator.Tenant.IsDeleted
                    || creator.Tenant.IsSuspended
                )
                {
                    return (
                        null,
                        StatusCodes.Status403Forbidden,
                        "Forbidden",
                        "API key tenant is inactive or suspended."
                    );
                }
            }

            var tokenData = securityService.ExtractTokenData(creator);
            return (
                new CreatorSecurityContext(
                    tokenData.Roles,
                    tokenData.Permissions,
                    tokenData.RestrictedFields,
                    tokenData.PermissionScopes
                ),
                null,
                null,
                null
            );
        }

        var cachedPermissions = await permissionCache.GetPermissionsAsync(
            creatorId,
            context.RequestAborted
        );
        if (cachedPermissions is null || cachedPermissions.Count == 0)
        {
            return (
                null,
                StatusCodes.Status401Unauthorized,
                "Unauthorized",
                "API key creator principal permissions could not be resolved."
            );
        }

        var cachedRoles =
            await permissionCache.GetRolesAsync(creatorId, context.RequestAborted) ?? [];
        var cachedRestrictedFields =
            await permissionCache.GetRestrictedFieldsAsync(creatorId, context.RequestAborted)
            ?? new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var cachedPermissionScopes =
            await permissionCache.GetPermissionScopesAsync(creatorId, context.RequestAborted)
            ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        return (
            new CreatorSecurityContext(
                cachedRoles,
                cachedPermissions,
                cachedRestrictedFields,
                cachedPermissionScopes
            ),
            null,
            null,
            null
        );
    }

    private static async Task WriteErrorResponseAsync(
        HttpContext context,
        int statusCode,
        string error,
        string message
    )
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { error, message }, context.RequestAborted);
    }
}
