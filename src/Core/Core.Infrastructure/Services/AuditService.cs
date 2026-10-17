using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Constants;
using Core.Application.DTOs;
using Core.Domain.Entities;
using Core.Infrastructure.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Audit service implementation that logs to database.
/// Uses background processing for non-blocking writes.
/// </summary>
public class AuditService : IAuditService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ICurrentUser _currentUser;
    private readonly IHttpContextInfo _httpContextInfo;
    private readonly IHubContext<AuditHub, IAuditHubClient> _hubContext;
    private readonly ILogger<AuditService> _logger;

    public AuditService(
        IServiceScopeFactory scopeFactory,
        ICurrentUser currentUser,
        IHttpContextInfo httpContextInfo,
        IHubContext<AuditHub, IAuditHubClient> hubContext,
        ILogger<AuditService> logger
    )
    {
        _scopeFactory = scopeFactory;
        _currentUser = currentUser;
        _httpContextInfo = httpContextInfo;
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task LogRequestAsync(
        string httpMethod,
        string endpoint,
        int statusCode,
        long durationMs,
        string? correlationId = null,
        CancellationToken ct = default
    )
    {
        var log = new AuditLog
        {
            Id = Guid.NewGuid(),
            EventType = AuditEventTypes.Request,
            HttpMethod = httpMethod,
            Endpoint = endpoint,
            StatusCode = statusCode,
            DurationMs = durationMs,
            IsSuccess = statusCode < 400,
            CorrelationId = correlationId ?? _httpContextInfo.CorrelationId,
            UserId = _currentUser.Id,
            TenantId = _currentUser.EffectiveTenantId,
            Username = _currentUser.Username,
            IsAdmin = _currentUser.IsAdmin,
            IpAddress = _httpContextInfo.IpAddress,
            UserAgent = _httpContextInfo.UserAgent,
            ModuleTag = DetectModuleFromEndpoint(endpoint),
            Timestamp = DateTime.UtcNow,
        };

        await WriteLogAsync(log, ct);
    }

    public async Task LogLoginAttemptAsync(
        string username,
        bool isSuccess,
        bool isAdmin,
        string? errorMessage = null,
        CancellationToken ct = default
    )
    {
        var log = new AuditLog
        {
            Id = Guid.NewGuid(),
            EventType = isSuccess ? AuditEventTypes.Login : AuditEventTypes.LoginFailed,
            Username = username,
            TenantId = _currentUser.EffectiveTenantId,
            IsAdmin = isAdmin,
            IsSuccess = isSuccess,
            ErrorMessage = errorMessage,
            IpAddress = _httpContextInfo.IpAddress,
            UserAgent = _httpContextInfo.UserAgent,
            CorrelationId = _httpContextInfo.CorrelationId,
            ModuleTag = "Identity",
            Timestamp = DateTime.UtcNow,
        };

        await WriteLogAsync(log, ct);
    }

    public async Task LogEntityChangeAsync(
        string eventType,
        string entityType,
        string? entityId,
        string? oldValues,
        string? newValues,
        string? changedProperties = null,
        CancellationToken ct = default
    )
    {
        var log = new AuditLog
        {
            Id = Guid.NewGuid(),
            EventType = eventType,
            EntityType = entityType,
            EntityId = entityId,
            OldValues = oldValues,
            NewValues = newValues,
            ChangedProperties = changedProperties,
            UserId = _currentUser.Id,
            TenantId = _currentUser.EffectiveTenantId,
            Username = _currentUser.Username,
            IsAdmin = _currentUser.IsAdmin,
            IpAddress = _httpContextInfo.IpAddress,
            UserAgent = _httpContextInfo.UserAgent,
            CorrelationId = _httpContextInfo.CorrelationId,
            ModuleTag = DetectModuleFromEntityType(entityType),
            IsSuccess = true,
            Timestamp = DateTime.UtcNow,
        };

        await WriteLogAsync(log, ct);
    }

    /// <summary>
    /// Writes an entity-change audit event delivered from a module outbox. The stable audit ID makes
    /// repeated delivery safe; persistence errors escape so the owning outbox message is retried.
    /// </summary>
    /// <param name="auditLog">The committed and redacted entity-change snapshot.</param>
    /// <param name="ct">Cancellation token for persistence.</param>
    /// <returns>A task that completes after the central audit write is durable.</returns>
    public async Task WriteCommittedEntityChangeAsync(AuditLog auditLog, CancellationToken ct = default)
    {
        auditLog.ModuleTag ??= DetectModuleFromEntityType(auditLog.EntityType);

        using (var scope = _scopeFactory.CreateScope())
        {
            var context = scope.ServiceProvider.GetService<IAuditDbContext>()
                ?? throw new InvalidOperationException(
                    "Committed entity audit delivery requires an audit database context.");

            // Outbox workers run without a tenant context. Ignore the tenant query filter only
            // for this exact ID lookup so a redelivery can find its prior write regardless of
            // whether TenantId is populated or null (system/platform seed events).
            if (await context.AuditLogs
                .IgnoreQueryFilters()
                .AsNoTracking()
                .AnyAsync(log => log.Id == auditLog.Id, ct))
                return;

            if (context is DbContext dbContext &&
                dbContext.Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true)
            {
                var utcTimestamp = auditLog.Timestamp.Kind == DateTimeKind.Utc
                    ? auditLog.Timestamp
                    : DateTime.SpecifyKind(auditLog.Timestamp, DateTimeKind.Utc);

                await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO identity.audit_logs (
                        id, changed_properties, correlation_id, duration_ms, endpoint, entity_id, entity_type,
                        error_message, event_type, http_method, ip_address, is_admin, is_success, metadata,
                        module_tag, new_values, old_values, status_code, tenant_id, "timestamp", user_agent,
                        user_id, username
                    ) VALUES (
                        {auditLog.Id}, {auditLog.ChangedProperties}, {auditLog.CorrelationId}, {auditLog.DurationMs}, {auditLog.Endpoint}, {auditLog.EntityId}, {auditLog.EntityType},
                        {auditLog.ErrorMessage}, {auditLog.EventType}, {auditLog.HttpMethod}, {auditLog.IpAddress}, {auditLog.IsAdmin}, {auditLog.IsSuccess}, {auditLog.Metadata},
                        {auditLog.ModuleTag}, {auditLog.NewValues}, {auditLog.OldValues}, {auditLog.StatusCode}, {auditLog.TenantId}, {utcTimestamp}, {auditLog.UserAgent},
                        {auditLog.UserId}, {auditLog.Username}
                    )
                    ON CONFLICT (id) DO NOTHING;
                """, ct);
            }
            else
            {
                context.AuditLogs.Add(auditLog);
                try
                {
                    await context.SaveChangesAsync(ct);
                }
                catch (DbUpdateException)
                {
                    // Two outbox workers may deliver the same event concurrently. A fresh context is
                    // required because a failed provider transaction cannot safely issue this check.
                    using var verifyScope = _scopeFactory.CreateScope();
                    var verificationContext = verifyScope.ServiceProvider.GetService<IAuditDbContext>()
                        ?? throw new InvalidOperationException(
                            "Committed entity audit delivery requires an audit database context.");

                    if (await verificationContext.AuditLogs
                        .IgnoreQueryFilters()
                        .AsNoTracking()
                        .AnyAsync(log => log.Id == auditLog.Id, ct))
                    {
                        return;
                    }

                    throw;
                }
            }
        }

        if (auditLog.EventType != AuditEventTypes.Request)
            _ = BroadcastAuditEventAsync(auditLog);
    }

    public async Task LogSecurityEventAsync(
        string eventType,
        string? details = null,
        CancellationToken ct = default
    )
    {
        var log = new AuditLog
        {
            Id = Guid.NewGuid(),
            EventType = eventType,
            Metadata = details,
            UserId = _currentUser.Id,
            TenantId = _currentUser.EffectiveTenantId,
            Username = _currentUser.Username,
            IsAdmin = _currentUser.IsAdmin,
            IpAddress = _httpContextInfo.IpAddress,
            UserAgent = _httpContextInfo.UserAgent,
            CorrelationId = _httpContextInfo.CorrelationId,
            ModuleTag = "Identity",
            Timestamp = DateTime.UtcNow,
        };

        await WriteLogAsync(log, ct);
    }

    public async Task LogErrorAsync(
        string endpoint,
        string errorMessage,
        string? correlationId = null,
        CancellationToken ct = default
    )
    {
        var log = new AuditLog
        {
            Id = Guid.NewGuid(),
            EventType = AuditEventTypes.Error,
            Endpoint = endpoint,
            ErrorMessage = errorMessage,
            IsSuccess = false,
            CorrelationId = correlationId ?? _httpContextInfo.CorrelationId,
            UserId = _currentUser.Id,
            TenantId = _currentUser.EffectiveTenantId,
            Username = _currentUser.Username,
            IsAdmin = _currentUser.IsAdmin,
            IpAddress = _httpContextInfo.IpAddress,
            UserAgent = _httpContextInfo.UserAgent,
            ModuleTag = DetectModuleFromEndpoint(endpoint),
            Timestamp = DateTime.UtcNow,
        };

        await WriteLogAsync(log, ct);
    }

    public async Task WriteLogAsync(AuditLog log, CancellationToken ct = default)
    {
        try
        {
            // Use a new scope to get a fresh DbContext (avoid concurrency issues)
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetService<IAuditDbContext>();

            if (context is null)
            {
                // IAuditDbContext is not registered (non-Identity container) — skip audit write
                _logger.LogDebug(
                    "Audit write skipped: no IAuditDbContext registered in this container."
                );
                return;
            }

            if (context is DbContext dbContext &&
                dbContext.Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true)
            {
                var utcTimestamp = log.Timestamp.Kind == DateTimeKind.Utc
                    ? log.Timestamp
                    : DateTime.SpecifyKind(log.Timestamp, DateTimeKind.Utc);

                await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO identity.audit_logs (
                        id, changed_properties, correlation_id, duration_ms, endpoint, entity_id, entity_type,
                        error_message, event_type, http_method, ip_address, is_admin, is_success, metadata,
                        module_tag, new_values, old_values, status_code, tenant_id, "timestamp", user_agent,
                        user_id, username
                    ) VALUES (
                        {log.Id}, {log.ChangedProperties}, {log.CorrelationId}, {log.DurationMs}, {log.Endpoint}, {log.EntityId}, {log.EntityType},
                        {log.ErrorMessage}, {log.EventType}, {log.HttpMethod}, {log.IpAddress}, {log.IsAdmin}, {log.IsSuccess}, {log.Metadata},
                        {log.ModuleTag}, {log.NewValues}, {log.OldValues}, {log.StatusCode}, {log.TenantId}, {utcTimestamp}, {log.UserAgent},
                        {log.UserId}, {log.Username}
                    )
                    ON CONFLICT (id) DO NOTHING;
                """, ct);
            }
            else
            {
                context.AuditLogs.Add(log);
                await context.SaveChangesAsync(ct);
            }

            // Broadcast via SignalR — skip routine request logs to avoid
            // infinite loop (dashboard GET → audit → SignalR → invalidate → refetch → ∞)
            if (log.EventType != AuditEventTypes.Request)
            {
                _ = BroadcastAuditEventAsync(log);
            }
        }
        catch (Exception ex)
        {
            // Never let audit logging crash the application
            _logger.LogError(
                ex,
                "Failed to write audit log: {EventType} - {Message}",
                log.EventType,
                ex.Message
            );
        }
    }

    /// <summary>
    /// Broadcast audit event to connected SignalR clients.
    /// Sends to tenant-specific group and global group.
    /// Fire-and-forget — errors are logged but never propagated.
    /// </summary>
    private async Task BroadcastAuditEventAsync(AuditLog log)
    {
        try
        {
            var dto = new AuditEventDto
            {
                Id = log.Id,
                EventType = log.EventType,
                EntityType = log.EntityType,
                EntityId = log.EntityId,
                Username = log.Username,
                IsSuccess = log.IsSuccess,
                Timestamp = log.Timestamp,
                TenantId = log.TenantId,
            };

            // Send to tenant-specific group
            if (log.TenantId.HasValue)
            {
                await _hubContext
                    .Clients.Group(HubGroupNames.ForTenant(log.TenantId.Value))
                    .AuditEvent(dto);
            }

            // Always send to global group (super admins)
            await _hubContext.Clients.Group(HubGroupNames.Global).AuditEvent(dto);
        }
        catch (Exception ex)
        {
            // Never let SignalR errors affect audit logging
            _logger.LogWarning(
                ex,
                "Failed to broadcast audit event via SignalR: {EventType}",
                log.EventType
            );
        }
    }

    // ── Module Auto-Detection ──────────────────────────────────────────

    /// <summary>
    /// Detect the originating module from an API endpoint path.
    /// Maps controller names to module names.
    /// "/api/admins/123" → "Identity", "/api/editions" → "Entitlements"
    /// </summary>
    private static string? DetectModuleFromEndpoint(string? endpoint)
    {
        if (string.IsNullOrEmpty(endpoint))
            return null;

        // Parse: /api/{controller}/... → extract controller segment
        var segments = endpoint.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 2)
            return null;

        // segments[0] = "api", segments[1] = controller name
        var controller = segments.Length >= 2 ? segments[1].ToLowerInvariant() : null;
        if (controller is null)
            return null;

        return controller switch
        {
            // Identity module controllers
            "auth" or "admins" or "users" or "roles" or "permissions"
            or "tenants" or "menu-items" or "user-groups" or "dashboard"
            or "notifications" or "webhooks" or "settings" or "identity-providers"
            or "external-logins" or "message-templates" or "login-themes"
            => "Identity",

            // Entitlements module controllers
            "editions" or "features" or "subscriptions" or "tenant-overrides"
            or "entitlements"
            => "Entitlements",

            // Audit & system
            "audit-logs" or "health" or "metrics"
            => "System",

            // Default: use the controller name as-is (future modules auto-map)
            _ => char.ToUpperInvariant(controller[0]) + controller[1..],
        };
    }

    /// <summary>
    /// Detect the module from entity type name (used in entity change auditing).
    /// "Admin" → "Identity", "Edition" → "Entitlements"
    /// </summary>
    private static string? DetectModuleFromEntityType(string? entityType)
    {
        if (string.IsNullOrEmpty(entityType))
            return null;

        return entityType switch
        {
            "Admin" or "User" or "Role" or "Permission" or "Tenant"
            or "RolePermission" or "AdminRole" or "RefreshToken" or "OtpCode"
            or "MenuItem" or "TenantPermission" or "TenantSettings"
            or "UserGroup" or "WebhookSubscription" or "LoginTheme"
            or "NotificationPreference" or "MessageTemplate"
            => "Identity",

            "Edition" or "Feature" or "EditionFeature" or "TenantSubscription"
            or "TenantFeatureOverride"
            => "Entitlements",

            _ => null, // Unknown entity — leave null
        };
    }
}

/// <summary>
/// Interface for DbContext that supports audit logs.
/// Implemented by module DbContexts that want audit logging.
/// </summary>
public interface IAuditDbContext
{
    DbSet<AuditLog> AuditLogs { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
