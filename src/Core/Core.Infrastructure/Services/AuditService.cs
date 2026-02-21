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
            IsSuccess = true,
            Timestamp = DateTime.UtcNow,
        };

        await WriteLogAsync(log, ct);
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

            context.AuditLogs.Add(log);
            await context.SaveChangesAsync(ct);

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
