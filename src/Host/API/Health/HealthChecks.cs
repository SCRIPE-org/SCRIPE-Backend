using AstraFlow.Diagnostics;
using Core.Application.Abstractions;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.Settings;
using Core.Infrastructure.Storage;
using Entitlements.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace API.Health;

/// <summary>
/// Database health check — verifies the primary DbContext can connect.
/// Tags: db, ready, startup, deep
/// </summary>
public class DatabaseHealthCheck : IHealthCheck
{
    private readonly IdentityDbContext _context;

    public DatabaseHealthCheck(IdentityDbContext context)
    {
        _context = context;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var canConnect = await _context.Database.CanConnectAsync(cancellationToken);

            if (canConnect)
            {
                return HealthCheckResult.Healthy("Database connection is healthy");
            }

            return HealthCheckResult.Unhealthy("Cannot connect to database");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Database check failed", ex);
        }
    }
}

/// <summary>
/// Stripe webhook operational health check.
/// Reports safe counts for stuck webhook events and direct-checkout sessions without exposing PII.
/// Tags: payments, stripe, ready, deep
/// </summary>
public class StripeWebhookOperationalHealthCheck : IHealthCheck
{
    private static readonly TimeSpan StaleProcessingAge = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan RecoveryRetryAge = TimeSpan.FromMinutes(5);

    private readonly IServiceScopeFactory _scopeFactory;

    public StripeWebhookOperationalHealthCheck(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        using var scope = _scopeFactory.CreateScope();

        var stripeEvents = scope.ServiceProvider.GetService<IStripeEventLogRepository>();
        var paymobEvents = scope.ServiceProvider.GetService<IPaymobEventLogRepository>();
        var pendingSessions = scope.ServiceProvider.GetService<IPendingSignupSessionRepository>();

        if (stripeEvents is null || paymobEvents is null || pendingSessions is null)
        {
            return HealthCheckResult.Healthy(
                "Entitlements module not loaded; Stripe webhook operational check skipped"
            );
        }

        try
        {
            using var _ = RlsElevationScope.BeginAmbient(
                RlsElevationReason.HealthCheck,
                "StripeWebhookOperationalHealthCheck"
            );

            var now = DateTime.UtcNow;
            var staleCutoff = now.Subtract(StaleProcessingAge);
            var retryCutoff = now.Subtract(RecoveryRetryAge);

            var failedEvents = await stripeEvents.CountByStatusAsync("Failed", cancellationToken);
            var recoveryPendingEvents = await stripeEvents.CountByStatusAsync(
                "RecoveryPending",
                cancellationToken
            );
            var requiresReviewEvents = await stripeEvents.CountByStatusAsync(
                "RequiresReview",
                cancellationToken
            );
            var staleProcessingEvents = await stripeEvents.CountProcessingOlderThanAsync(
                staleCutoff,
                cancellationToken
            );

            var paymobFailedEvents = await paymobEvents.CountByStatusAsync(
                "Failed",
                cancellationToken
            );
            var paymobRecoveryPendingEvents = await paymobEvents.CountByStatusAsync(
                "RecoveryPending",
                cancellationToken
            );
            var paymobRequiresReviewEvents = await paymobEvents.CountByStatusAsync(
                "RequiresReview",
                cancellationToken
            );
            var paymobStaleProcessingEvents = await paymobEvents.CountProcessingOlderThanAsync(
                staleCutoff,
                cancellationToken
            );

            var expiredSessions = await pendingSessions.CountExpiredAsync(cancellationToken);
            var awaitingReadBackSessions = await pendingSessions.CountAwaitingCheckoutReadBackAsync(
                staleCutoff,
                cancellationToken
            );
            var recoveryPendingSessions = await pendingSessions.CountRecoveryPendingAsync(
                retryCutoff,
                cancellationToken
            );
            var staleProcessingSessions = await pendingSessions.CountStaleProcessingAsync(
                staleCutoff,
                cancellationToken
            );

            var data = new Dictionary<string, object>
            {
                ["failed_events"] = failedEvents,
                ["recovery_pending_events"] = recoveryPendingEvents,
                ["requires_review_events"] = requiresReviewEvents,
                ["stale_processing_events"] = staleProcessingEvents,
                ["paymob_failed_events"] = paymobFailedEvents,
                ["paymob_recovery_pending_events"] = paymobRecoveryPendingEvents,
                ["paymob_requires_review_events"] = paymobRequiresReviewEvents,
                ["paymob_stale_processing_events"] = paymobStaleProcessingEvents,
                ["expired_pending_sessions"] = expiredSessions,
                ["awaiting_read_back_sessions"] = awaitingReadBackSessions,
                ["recovery_pending_sessions"] = recoveryPendingSessions,
                ["stale_processing_sessions"] = staleProcessingSessions,
                ["stale_processing_age_minutes"] = StaleProcessingAge.TotalMinutes,
                ["recovery_retry_age_minutes"] = RecoveryRetryAge.TotalMinutes,
            };

            if (
                requiresReviewEvents > 0
                || recoveryPendingEvents > 0
                || staleProcessingEvents > 0
                || paymobRequiresReviewEvents > 0
                || paymobRecoveryPendingEvents > 0
                || paymobStaleProcessingEvents > 0
                || recoveryPendingSessions > 0
                || staleProcessingSessions > 0
            )
            {
                return HealthCheckResult.Degraded(
                    "Payment webhook/direct-checkout fulfillment backlog requires operator attention",
                    data: data
                );
            }

            if (failedEvents > 0 || paymobFailedEvents > 0)
            {
                return HealthCheckResult.Degraded(
                    "Payment webhook failures recorded; inspect provider event logs before go-live",
                    data: data
                );
            }

            return HealthCheckResult.Healthy(
                "Payment webhook/direct-checkout operational state is clear",
                data
            );
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Degraded("Payment webhook operational check failed", ex);
        }
    }
}

/// <summary>
/// Redis health check — verifies Redis connectivity and measures latency.
/// Only registered when Cache.Mode = "Redis".
/// Tags: cache, ready, deep
/// </summary>
public class RedisHealthCheck : IHealthCheck
{
    private readonly IConnectionMultiplexer? _redis;

    public RedisHealthCheck(IServiceProvider serviceProvider)
    {
        // Redis may not be registered — graceful null check
        _redis = serviceProvider.GetService<IConnectionMultiplexer>();
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        if (_redis is null)
        {
            return HealthCheckResult.Healthy("Redis not configured (using in-memory cache)");
        }

        try
        {
            var db = _redis.GetDatabase();
            var start = DateTime.UtcNow;
            await db.PingAsync();
            var latency = (DateTime.UtcNow - start).TotalMilliseconds;

            var data = new Dictionary<string, object>
            {
                { "latency_ms", latency },
                { "connected_clients", _redis.GetCounters().TotalOutstanding },
                { "is_connected", _redis.IsConnected },
            };

            if (latency > 100)
            {
                return HealthCheckResult.Degraded(
                    $"Redis responding slowly ({latency:F1}ms)",
                    data: data
                );
            }

            return HealthCheckResult.Healthy($"Redis healthy (latency: {latency:F1}ms)", data);
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Redis connection failed", ex);
        }
    }
}

/// <summary>
/// SMTP health check — verifies the mail server is reachable.
/// Does NOT send an email — just opens a TCP connection to the SMTP host.
/// Tags: smtp, deep
/// </summary>
public class SmtpHealthCheck : IHealthCheck
{
    private readonly IConfiguration _configuration;

    public SmtpHealthCheck(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        var mode = _configuration["Email:Mode"];
        if (string.Equals(mode, "Dev", StringComparison.OrdinalIgnoreCase))
        {
            return HealthCheckResult.Healthy("Email mode Dev configured");
        }

        var provider = _configuration["Email:Provider"] ?? "Smtp";
        if (string.Equals(provider, "Dev", StringComparison.OrdinalIgnoreCase))
        {
            return HealthCheckResult.Healthy("Email provider Dev configured");
        }

        if (string.Equals(provider, "Resend", StringComparison.OrdinalIgnoreCase))
        {
            var apiKey = _configuration["Email:Resend:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                var fallbackPass = _configuration["Email:Pass"];
                if (
                    !string.IsNullOrWhiteSpace(fallbackPass)
                    && fallbackPass.StartsWith("re_", StringComparison.OrdinalIgnoreCase)
                )
                {
                    apiKey = fallbackPass;
                }
            }

            if (
                Communication.Infrastructure.Services.ResendEmailSender.IsMissingOrPlaceholderApiKey(
                    apiKey
                )
            )
            {
                return HealthCheckResult.Degraded(
                    "Email provider Resend selected but API key is missing"
                );
            }
            return HealthCheckResult.Healthy("Email provider Resend (HTTPS API) configured");
        }

        var host = _configuration["Email:Host"] ?? _configuration["Email:Smtp:Host"];
        var portStr = _configuration["Email:Port"] ?? _configuration["Email:Smtp:Port"];

        if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(portStr))
        {
            return HealthCheckResult.Healthy("SMTP not configured");
        }

        if (!int.TryParse(portStr, out var port))
        {
            return HealthCheckResult.Unhealthy($"Invalid SMTP port: {portStr}");
        }

        try
        {
            using var client = new System.Net.Sockets.TcpClient();
            var connectTask = client.ConnectAsync(host, port, cancellationToken);
            var timeoutTask = Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);

            var completed = await Task.WhenAny(connectTask.AsTask(), timeoutTask);

            if (completed == timeoutTask)
            {
                return HealthCheckResult.Unhealthy($"SMTP connection timed out ({host}:{port})");
            }

            if (client.Connected)
            {
                return HealthCheckResult.Healthy($"SMTP reachable ({host}:{port})");
            }

            return HealthCheckResult.Unhealthy($"SMTP connection refused ({host}:{port})");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy($"SMTP check failed ({host}:{port})", ex);
        }
    }
}

/// <summary>
/// Blob Storage health check — validates the configured storage backend is accessible.
/// Local: checks directory exists and is writable.
/// Cloud: tests connectivity by checking a known container/bucket path.
/// Tags: storage, deep
/// </summary>
public class StorageHealthCheck : IHealthCheck
{
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;
    private readonly IBlobStorage? _blobStorage;

    public StorageHealthCheck(
        IConfiguration configuration,
        IWebHostEnvironment environment,
        IBlobStorage? blobStorage = null
    )
    {
        _configuration = configuration;
        _environment = environment;
        _blobStorage = blobStorage;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        var provider = _configuration["BlobStorage:Provider"] ?? "Local";

        try
        {
            if (provider.Equals("Local", StringComparison.OrdinalIgnoreCase))
            {
                return await CheckLocalDirectoryAsync(
                    fullPath: ResolveLocalRootPath(),
                    cancellationToken
                );
            }

            if (_blobStorage is IBlobStorageFallbackStatus { IsUsingLocalFallback: true } fallback)
            {
                await CheckLocalDirectoryAsync(ResolveLocalRootPath(), cancellationToken);
                return HealthCheckResult.Degraded(
                    $"Blob storage '{provider}' fell back to Local storage in Development: {fallback.FallbackReason}"
                );
            }

            if (_blobStorage is not null)
            {
                await _blobStorage.ExistsAsync(
                    "health-check",
                    $"probe-{Guid.NewGuid():N}",
                    cancellationToken
                );

                if (
                    _blobStorage is IBlobStorageFallbackStatus
                    {
                        IsUsingLocalFallback: true
                    } postProbeFallback
                )
                {
                    return HealthCheckResult.Degraded(
                        $"Blob storage '{provider}' fell back to Local storage in Development: {postProbeFallback.FallbackReason}"
                    );
                }

                return HealthCheckResult.Healthy($"Blob storage healthy ({provider})");
            }

            var connectionString = _configuration["BlobStorage:ConnectionString"];
            var awsRegion = _configuration["BlobStorage:AwsRegion"];
            var bucketName = _configuration["BlobStorage:BucketName"];
            if (
                string.IsNullOrEmpty(connectionString)
                && string.IsNullOrEmpty(awsRegion)
                && string.IsNullOrEmpty(bucketName)
            )
            {
                return HealthCheckResult.Unhealthy(
                    $"Blob storage provider '{provider}' is missing endpoint or bucket configuration"
                );
            }

            return HealthCheckResult.Healthy($"Blob storage configured ({provider})");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy($"Storage check failed ({provider})", ex);
        }
    }

    private string ResolveLocalRootPath()
    {
        var basePath = _configuration["BlobStorage:BasePath"] ?? "FileHost";
        return Path.IsPathRooted(basePath)
            ? basePath
            : Path.Combine(_environment.ContentRootPath, basePath);
    }

    private static async Task<HealthCheckResult> CheckLocalDirectoryAsync(
        string fullPath,
        CancellationToken ct
    )
    {
        Directory.CreateDirectory(fullPath);

        var testFile = Path.Combine(fullPath, $".health-check-{Guid.NewGuid():N}");
        await File.WriteAllTextAsync(testFile, "ok", ct);
        File.Delete(testFile);

        return HealthCheckResult.Healthy($"Local storage healthy ({fullPath})");
    }
}

/// <summary>
/// Startup health check — validates that the application has fully initialized.
/// Used for Kubernetes startup probes to avoid killing pods during slow initialization.
/// Tags: startup
/// </summary>
public class StartupHealthCheck : IHealthCheck
{
    private readonly IdentityDbContext _context;

    public StartupHealthCheck(IdentityDbContext context)
    {
        _context = context;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            // Verify database is reachable AND has been migrated
            var canConnect = await _context.Database.CanConnectAsync(cancellationToken);
            if (!canConnect)
            {
                return HealthCheckResult.Unhealthy("Database not reachable during startup");
            }

            // Verify seed data exists (at minimum, the system roles should exist)
            using var _ = RlsElevationScope.BeginAmbient(
                RlsElevationReason.HealthCheck,
                "StartupHealthCheck.RolesExist"
            );
            var hasSeedData = await _context.Roles.AnyAsync(cancellationToken);
            if (!hasSeedData)
            {
                return HealthCheckResult.Unhealthy(
                    "Database seed data not found — migrations may not have run"
                );
            }

            return HealthCheckResult.Healthy(
                "Application startup complete — database migrated and seeded"
            );
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Startup check failed", ex);
        }
    }
}

/// <summary>
/// AstraFlow diagnostics health check — surfaces the registration report summary
/// (handler counts, mapping rule counts, finding counts) as structured health check data.
///
/// Tags: astraflow, ready, deep
/// </summary>
public class AstraFlowHealthCheck(IAstraFlowDiagnosticsReporter reporter) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var report = reporter.CreateReport();
            var summary = report.Summary;
            var totalFindings =
                summary.InfoCount + summary.WarningCount + summary.ErrorCount + summary.FatalCount;

            var data = new Dictionary<string, object>
            {
                { "request_handlers", summary.RequestHandlerCount },
                { "notification_handlers", summary.NotificationHandlerCount },
                { "pipeline_behaviors", summary.PipelineBehaviorCount },
                { "mapping_rules", summary.MappingRuleCount },
                { "convention_profiles", summary.MappingPlanCount },
                { "projections", summary.ProjectionCount },
                { "total_findings", totalFindings },
                { "warning_count", summary.WarningCount },
                { "error_count", summary.ErrorCount },
            };

            if (summary.HasErrors)
            {
                var errorMessages = string.Join(
                    "; ",
                    report
                        .Findings.Where(f => f.Severity >= DiagnosticSeverity.Error)
                        .Select(f => $"[{f.Code}] {f.Message}")
                );

                return Task.FromResult(
                    HealthCheckResult.Unhealthy(
                        $"AstraFlow has {summary.ErrorCount} error finding(s): {errorMessages}",
                        data: data
                    )
                );
            }

            if (summary.WarningCount > 0)
            {
                return Task.FromResult(
                    HealthCheckResult.Degraded(
                        $"AstraFlow healthy with {summary.WarningCount} warning(s). "
                            + $"Handlers: {summary.RequestHandlerCount}, Rules: {summary.MappingRuleCount}.",
                        data: data
                    )
                );
            }

            return Task.FromResult(
                HealthCheckResult.Healthy(
                    $"AstraFlow healthy. Handlers: {summary.RequestHandlerCount}, "
                        + $"Rules: {summary.MappingRuleCount}, Plans: {summary.MappingPlanCount}, "
                        + $"Behaviors: {summary.PipelineBehaviorCount}.",
                    data
                )
            );
        }
        catch (Exception ex)
        {
            return Task.FromResult(
                HealthCheckResult.Unhealthy("AstraFlow diagnostics check failed", ex)
            );
        }
    }
}
