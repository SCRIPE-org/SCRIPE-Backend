using System.Diagnostics;
using System.Globalization;
using System.Security.Claims;
using API.Security;
using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Integrations.Application.Commands;
using Integrations.Domain.Entities;
using Integrations.Domain.Services;
using Integrations.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace API.Middleware;

/// <summary>
/// Records usage for API key authenticated requests.
/// Enforces protective per-minute budgets before rolling monthly quotas using an atomic
/// <see cref="IApiKeyCounterStore"/> (no process-local global lock).
/// Only runs for requests authenticated via API key (X-API-Key header present).
/// </summary>
public class ApiKeyUsageMiddleware(RequestDelegate next, IServiceProvider serviceProvider)
{
    private const int MaxEndpointLogLength = 500;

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
            await RejectInvalidKeyAsync(context);
            return;
        }

        // ASP.NET binds InvokeAsync parameters before the header check. Split hosts
        // without Integrations or the atomic counter store must fail closed.
        var services = context.RequestServices;
        if (
            services.GetService<IntegrationsDbContext>() is not { } db
            || services.GetService<ICacheService>() is not { } cache
            || services.GetService<IUserPermissionCache>() is not { } permissionCache
            || services.GetService<IApiKeyCounterStore>() is not { } counterStore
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
                .FirstOrDefaultAsync(
                    k => k.KeyHash == keyHash && !k.IsDeleted,
                    context.RequestAborted
                );
        }

        var clock = services.GetService<TimeProvider>() ?? TimeProvider.System;
        var now = clock.GetUtcNow().UtcDateTime;
        if (apiKey == null || apiKey.IsRevoked || apiKey.IsExpiredAt(now))
        {
            await RejectInvalidKeyAsync(context);
            return;
        }

        // IP Whitelist check
        var callerIp = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        if (!ApiKeyAddressList.Allows(apiKey.IpWhitelist, context.Connection.RemoteIpAddress))
        {
            await WriteErrorResponseAsync(
                context,
                StatusCodes.Status403Forbidden,
                "Forbidden",
                "Client IP is not whitelisted."
            );
            return;
        }

        var sanitizedEndpoint = SanitizeEndpoint(context.Request.Path.Value);

        // 1. Protective per-minute burst budget evaluated FIRST (SCRIPE-985).
        //    Minute-limit 429 rejections MUST NOT consume the monthly quota.
        var effectiveLimit = apiKey.RateLimitPerMinute ?? 100;
        var minuteKey = $"ratelimit:apikey:{apiKey.Id}:{now:yyyyMMddHHmm}";
        long currentMinuteHits;
        try
        {
            currentMinuteHits = await counterStore.IncrementFixedWindowAsync(
                minuteKey,
                TimeSpan.FromMinutes(2),
                context.RequestAborted
            );
        }
        catch (ApiKeyCounterUnavailableException)
        {
            await WriteCounterUnavailableAsync(context);
            return;
        }

        var burstLimit =
            effectiveLimit + (long)effectiveLimit * (apiKey.BurstAllowancePercent ?? 0) / 100;
        if (currentMinuteHits > burstLimit)
        {
            var secondsToNextMinute = Math.Max(1, 60 - now.Second);
            var resetTime = now.AddSeconds(secondsToNextMinute);

            // Log the blocked request (best-effort telemetry; never leak key/header material).
            await LogBlockedRequestAsync(
                now,
                apiKey,
                429,
                0,
                callerIp,
                sanitizedEndpoint,
                context.Request.Method,
                serviceProvider,
                counterStore
            );

            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.RetryAfter = secondsToNextMinute.ToString(
                CultureInfo.InvariantCulture
            );
            context.Response.Headers["X-RateLimit-Limit"] = effectiveLimit.ToString(
                CultureInfo.InvariantCulture
            );
            context.Response.Headers["X-RateLimit-Remaining"] = "0";
            context.Response.Headers["X-RateLimit-Reset"] = new DateTimeOffset(resetTime)
                .ToUnixTimeSeconds()
                .ToString(CultureInfo.InvariantCulture);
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
                        reset = resetTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                    },
                },
                context.RequestAborted
            );
            return;
        }

        // 2. Rolling monthly quota evaluated ONLY after passing protective per-minute admission.
        //    Cold-cache baseline uses ApiKeyQuotaWindow (QuotaResetDay 1..28) and excludes 429 rows.
        if (apiKey.MonthlyQuota is int monthlyQuota)
        {
            var window = ApiKeyQuotaWindow.Resolve(now, apiKey.QuotaResetDay);
            var monthKey = window.CacheKey(apiKey.Id);
            long monthHits;
            try
            {
                monthHits = await counterStore.IncrementMonthlyQuotaAsync(
                    monthKey,
                    TimeSpan.FromDays(35),
                    async token =>
                    {
                        using (
                            rlsElevation?.Begin(
                                RlsElevationReason.PreAuthLookup,
                                "ApiKeyUsageMiddleware.CountMonthlyUsage"
                            )
                        )
                        {
                            return await db.Set<ApiKeyUsageLog>()
                                .IgnoreQueryFilters()
                                .AsNoTracking()
                                .Where(l =>
                                    l.ApiKeyId == apiKey.Id
                                    && l.TenantId == apiKey.TenantId
                                    && l.RequestedAt >= window.CycleStartUtc
                                    && l.RequestedAt < window.CycleEndUtc
                                    && l.StatusCode != 429
                                )
                                .CountAsync(token);
                        }
                    },
                    context.RequestAborted
                );
            }
            catch (ApiKeyCounterUnavailableException)
            {
                await WriteCounterUnavailableAsync(context);
                return;
            }

            if (monthHits > monthlyQuota)
            {
                var secondsToReset = Math.Max(
                    1,
                    (int)Math.Ceiling((window.CycleEndUtc - now).TotalSeconds)
                );

                await LogBlockedRequestAsync(
                    now,
                    apiKey,
                    429,
                    0,
                    callerIp,
                    sanitizedEndpoint,
                    context.Request.Method,
                    serviceProvider,
                    counterStore
                );

                context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.Response.Headers.CacheControl = "no-store";
                context.Response.Headers.RetryAfter = secondsToReset.ToString(
                    CultureInfo.InvariantCulture
                );
                context.Response.Headers["X-Quota-Limit"] = monthlyQuota.ToString(
                    CultureInfo.InvariantCulture
                );
                context.Response.Headers["X-Quota-Remaining"] = "0";
                context.Response.Headers["X-Quota-Reset"] = new DateTimeOffset(window.CycleEndUtc)
                    .ToUnixTimeSeconds()
                    .ToString(CultureInfo.InvariantCulture);
                context.Response.ContentType = "application/json";

                await context.Response.WriteAsJsonAsync(
                    new
                    {
                        error = new
                        {
                            code = "QuotaExceeded",
                            message = $"API key monthly quota exceeded. Limit is {monthlyQuota} requests/month.",
                            limit = monthlyQuota,
                            remaining = 0,
                            reset = window.CycleEndUtc.ToString(
                                "yyyy-MM-ddTHH:mm:ssZ",
                                CultureInfo.InvariantCulture
                            ),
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

        // Permission resolution may outlive the grant. Check only the authorization
        // fields again, without holding a transaction across the identity lookups.
        bool credentialValid;
        bool accessAllowed;
        using (
            rlsElevation?.Begin(
                RlsElevationReason.PreAuthLookup,
                "ApiKeyUsageMiddleware.VerifyDispatchGrant"
            )
        )
        {
            var current = await db.Set<ApiKey>()
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(k =>
                    k.Id == apiKey.Id
                    && k.TenantId == apiKey.TenantId
                    && k.CreatedBy == apiKey.CreatedBy
                    && !k.IsDeleted
                    && k.RevokedAt == null
                )
                .Select(k => new
                {
                    k.KeyHash,
                    k.ExpiresAt,
                    k.Scopes,
                    k.IpWhitelist,
                })
                .SingleOrDefaultAsync(context.RequestAborted);

            var dispatchTime = clock.GetUtcNow().UtcDateTime;
            credentialValid =
                current != null
                && string.Equals(current.KeyHash, keyHash, StringComparison.Ordinal)
                && (!current.ExpiresAt.HasValue || current.ExpiresAt.Value > dispatchTime)
                && !apiKey.IsExpiredAt(dispatchTime);
            accessAllowed =
                current != null
                && string.Equals(current.Scopes, apiKey.Scopes, StringComparison.Ordinal)
                && ApiKeyAddressList.Allows(current.IpWhitelist, context.Connection.RemoteIpAddress);
        }

        if (!credentialValid)
        {
            await RejectInvalidKeyAsync(context);
            return;
        }
        if (!accessAllowed)
        {
            await WriteErrorResponseAsync(
                context,
                StatusCodes.Status403Forbidden,
                "Forbidden",
                services.GetService<Core.Application.Localization.ILocalizer>()?["auth.forbidden"]
                    ?? Core.Application.Common.Error.Forbidden().Message
            );
            return;
        }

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
        var requestPath = sanitizedEndpoint;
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

                // Update distributed total hit counters (best-effort telemetry).
                try
                {
                    await counterStore.IncrementMetricCounterAsync(
                        $"hits:apikey:{apiKey.Id}:total",
                        apiKey.TotalHits
                    );
                    if (responseStatusCode >= 200 && responseStatusCode < 300)
                    {
                        await counterStore.IncrementMetricCounterAsync(
                            $"hits:apikey:{apiKey.Id}:success",
                            apiKey.TotalSuccessHits
                        );
                    }
                    else if (responseStatusCode >= 400)
                    {
                        await counterStore.IncrementMetricCounterAsync(
                            $"hits:apikey:{apiKey.Id}:failure",
                            apiKey.TotalFailureHits
                        );
                        if (responseStatusCode == 429)
                        {
                            await counterStore.IncrementMetricCounterAsync(
                                $"hits:apikey:{apiKey.Id}:blocked",
                                async token =>
                                    await scopedDb
                                        .Set<ApiKeyUsageLog>()
                                        .IgnoreQueryFilters()
                                        .AsNoTracking()
                                        .Where(l =>
                                            l.ApiKeyId == apiKey.Id
                                            && l.TenantId == apiKey.TenantId
                                            && l.StatusCode == 429
                                        )
                                        .CountAsync(token)
                            );
                        }
                    }
                }
                catch (ApiKeyCounterUnavailableException)
                {
                    // Telemetry counter outage must never fail post-response usage persistence.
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
                            RequestedAt = now,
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

    private static string SanitizeEndpoint(string? rawPath)
    {
        if (string.IsNullOrEmpty(rawPath))
        {
            return "/";
        }

        // Strip query fragment if ever injected and drop ASCII control chars (log-injection guard).
        var qIdx = rawPath.IndexOf('?', StringComparison.Ordinal);
        var path = qIdx >= 0 ? rawPath[..qIdx] : rawPath;
        var span = path.Length > MaxEndpointLogLength ? path[..MaxEndpointLogLength] : path;
        return new string(span.Where(c => !char.IsControl(c)).ToArray());
    }

    private async Task LogBlockedRequestAsync(
        DateTime requestedAt,
        ApiKey apiKey,
        int statusCode,
        long elapsedMs,
        string callerIp,
        string requestPath,
        string requestMethod,
        IServiceProvider serviceProvider,
        IApiKeyCounterStore counterStore
    )
    {
        // Best-effort telemetry counter increments for blocked requests.
        try
        {
            await counterStore.IncrementMetricCounterAsync(
                $"hits:apikey:{apiKey.Id}:total",
                apiKey.TotalHits
            );
            await counterStore.IncrementMetricCounterAsync(
                $"hits:apikey:{apiKey.Id}:failure",
                apiKey.TotalFailureHits
            );
            await counterStore.IncrementMetricCounterAsync(
                $"hits:apikey:{apiKey.Id}:blocked",
                async token =>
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
                        .AsNoTracking()
                        .Where(l =>
                            l.ApiKeyId == apiKey.Id
                            && l.TenantId == apiKey.TenantId
                            && l.StatusCode == 429
                        )
                        .CountAsync(token);
                }
            );
        }
        catch (ApiKeyCounterUnavailableException)
        {
            // Blocked response must still return 429 cleanly even if telemetry increment fails.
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
                            RequestedAt = requestedAt,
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

    private static Task RejectInvalidKeyAsync(HttpContext context) =>
        WriteErrorResponseAsync(
            context,
            StatusCodes.Status401Unauthorized,
            "Unauthorized",
            "Invalid, expired, or revoked API key."
        );

    private static Task WriteCounterUnavailableAsync(HttpContext context)
    {
        context.Response.Headers.RetryAfter = "30";
        return WriteErrorResponseAsync(
            context,
            StatusCodes.Status503ServiceUnavailable,
            Core.Application.Localization.ErrorCodes.ServiceUnavailable,
            "API key rate-limit or quota verification is temporarily unavailable."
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
        context.Response.Headers.CacheControl = "no-store";
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { error, message }, context.RequestAborted);
    }
}
