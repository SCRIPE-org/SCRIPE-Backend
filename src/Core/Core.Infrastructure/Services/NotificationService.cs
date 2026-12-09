using Core.Application.Abstractions;
using Core.Application.Constants;
using Core.Application.DTOs;
using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Hubs;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Notification service implementation.
/// Persists notifications atomically with durable idempotency records, supports bilingual text fields,
/// checks per-user NotificationPreference matrix &amp; Quiet Hours (with Critical Security Alert Bypass Law),
/// broadcasts via SignalR, and bridges to IEmailQueue with failed-send retry recovery.
/// </summary>
public sealed partial class NotificationService : INotificationService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHubContext<NotificationHub, INotificationHubClient> _hubContext;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEmailQueue? _emailQueue;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        IServiceScopeFactory scopeFactory,
        IHubContext<NotificationHub, INotificationHubClient> hubContext,
        IIdEncryptionService idEncryption,
        ILogger<NotificationService> logger,
        IEmailQueue? emailQueue = null
    )
    {
        _scopeFactory = scopeFactory;
        _hubContext = hubContext;
        _idEncryption = idEncryption;
        _emailQueue = emailQueue;
        _logger = logger;
    }

    private sealed record NotificationPayload(
        string Title,
        string Body,
        string? TitleEn,
        string? TitleAr,
        string? BodyEn,
        string? BodyAr,
        NotificationType Type,
        NotificationTarget Target,
        NotificationCategory Category,
        Guid? TenantId,
        string? ActionUrl,
        string? MetadataJson,
        string? IdempotencyKey
    );

    /// <inheritdoc />
    public async Task SendAsync(
        string title,
        string body,
        NotificationType type,
        NotificationTarget target,
        Guid? userId = null,
        Guid? tenantId = null,
        NotificationCategory category = NotificationCategory.General,
        string? actionUrl = null,
        string? metadataJson = null,
        CancellationToken ct = default,
        string? idempotencyKey = null,
        string? titleEn = null,
        string? titleAr = null,
        string? bodyEn = null,
        string? bodyAr = null
    )
    {
        var effectiveTitle = !string.IsNullOrWhiteSpace(title)
            ? title
            : (titleEn ?? titleAr ?? string.Empty);
        var effectiveBody = !string.IsNullOrWhiteSpace(body)
            ? body
            : (bodyEn ?? bodyAr ?? string.Empty);
        var normalizedKey = string.IsNullOrWhiteSpace(idempotencyKey)
            ? null
            : idempotencyKey.Trim();

        var payload = new NotificationPayload(
            effectiveTitle,
            effectiveBody,
            titleEn,
            titleAr,
            bodyEn,
            bodyAr,
            type,
            target,
            category,
            tenantId,
            actionUrl,
            metadataJson,
            normalizedKey
        );

        await using var scope = _scopeFactory.CreateAsyncScope();
        var rlsElevation = scope.ServiceProvider.GetService<IRlsElevationScope>();
        using var rlsScope = rlsElevation?.Begin(
            RlsElevationReason.BackgroundJob,
            "NotificationService.Send"
        )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.BackgroundJob,
                "NotificationService.Send"
            );
        var dbContext = scope.ServiceProvider.GetRequiredService<INotificationDbContext>();

        switch (target)
        {
            case NotificationTarget.User when userId.HasValue:
                if (!await dbContext.IsRecipientInTenantScopeAsync(userId.Value, tenantId, ct))
                {
                    _logger.LogWarning(
                        "Notification skipped because the recipient is outside the requested tenant scope."
                    );
                    break;
                }

                await DispatchForRecipientAsync(dbContext, userId.Value, payload, ct);
                _logger.LogInformation(
                    "Notification processed: {Title} → User {UserId}",
                    effectiveTitle,
                    userId.Value
                );
                break;

            case NotificationTarget.Role when userId.HasValue:
                var roleUserIds = await dbContext.GetUserIdsByRoleAsync(userId.Value, tenantId, ct);
                foreach (var uid in roleUserIds)
                {
                    await DispatchForRecipientAsync(dbContext, uid, payload, ct);
                }
                _logger.LogInformation(
                    "Notification processed: {Title} → Role {RoleId} ({Count} users)",
                    effectiveTitle,
                    userId.Value,
                    roleUserIds.Count
                );
                break;

            case NotificationTarget.Tenant when tenantId.HasValue:
                var tenantUserIds = await dbContext.GetUserIdsByTenantAsync(tenantId.Value, ct);
                foreach (var uid in tenantUserIds)
                {
                    await DispatchForRecipientAsync(dbContext, uid, payload, ct);
                }
                _logger.LogInformation(
                    "Notification processed: {Title} → Tenant {TenantId} ({Count} users)",
                    effectiveTitle,
                    tenantId.Value,
                    tenantUserIds.Count
                );
                break;

            case NotificationTarget.Broadcast:
                var allUserIds = tenantId.HasValue
                    ? await dbContext.GetUserIdsByTenantAsync(tenantId.Value, ct)
                    : await dbContext.GetAllUserIdsAsync(ct);
                foreach (var uid in allUserIds)
                {
                    await DispatchForRecipientAsync(dbContext, uid, payload, ct);
                }
                _logger.LogInformation(
                    "Notification broadcast: {Title} → {Count} users",
                    effectiveTitle,
                    allUserIds.Count
                );
                break;

            default:
                _logger.LogWarning(
                    "Notification skipped — unsupported target {Target} or missing IDs",
                    target
                );
                break;
        }
    }

    private async Task DispatchForRecipientAsync(
        INotificationDbContext dbContext,
        Guid targetUserId,
        NotificationPayload payload,
        CancellationToken ct
    )
    {
        var prefs = await dbContext
            .NotificationPreferences.AsNoTracking()
            .Where(p => p.UserId == targetUserId)
            .ToListAsync(ct);

        var isCriticalSecurity = payload.Category == NotificationCategory.Security;
        var isQuietHours =
            !isCriticalSecurity && IsWithinQuietHours(prefs, DateTime.UtcNow.TimeOfDay);

        var inAppPref = prefs.FirstOrDefault(p =>
            p.Channel == NotificationChannel.InApp && p.Category == payload.Category
        );
        var inAppEnabled = isCriticalSecurity || (inAppPref?.Enabled ?? true);

        var emailPref = prefs.FirstOrDefault(p =>
            p.Channel == NotificationChannel.Email && p.Category == payload.Category
        );
        var emailEnabled =
            isCriticalSecurity
            || (
                emailPref?.Enabled
                ?? (
                    payload.Category is NotificationCategory.Security or NotificationCategory.System
                )
            );
        var shouldAttemptEmail = emailEnabled && !isQuietHours && _emailQueue is not null;

        if (payload.IdempotencyKey is null)
        {
            await DispatchNonIdempotentAsync(
                dbContext,
                targetUserId,
                payload,
                inAppEnabled,
                shouldAttemptEmail,
                isQuietHours,
                isCriticalSecurity,
                ct
            );
            return;
        }

        await DispatchIdempotentAsync(
            dbContext,
            targetUserId,
            payload,
            inAppEnabled,
            shouldAttemptEmail,
            isQuietHours,
            isCriticalSecurity,
            ct
        );
    }

    private async Task DispatchNonIdempotentAsync(
        INotificationDbContext dbContext,
        Guid targetUserId,
        NotificationPayload payload,
        bool inAppEnabled,
        bool shouldAttemptEmail,
        bool isQuietHours,
        bool isCriticalSecurity,
        CancellationToken ct
    )
    {
        if (inAppEnabled)
        {
            var notification = BuildUserNotification(targetUserId, payload, DateTime.UtcNow);
            dbContext.UserNotifications.Add(notification);
            await dbContext.SaveChangesAsync(ct);

            if (!isQuietHours)
            {
                await PushSignalRAsync(dbContext, targetUserId, notification, ct);
            }
        }

        if (shouldAttemptEmail)
        {
            await EnqueueEmailNotificationAsync(
                dbContext,
                targetUserId,
                payload.Title,
                payload.Body,
                payload.Type,
                payload.Category,
                payload.ActionUrl,
                isCriticalSecurity,
                ct
            );
        }
    }

    private async Task DispatchIdempotentAsync(
        INotificationDbContext dbContext,
        Guid targetUserId,
        NotificationPayload payload,
        bool inAppEnabled,
        bool shouldAttemptEmail,
        bool isQuietHours,
        bool isCriticalSecurity,
        CancellationToken ct
    )
    {
        var dispatchKey = payload.IdempotencyKey!;
        var scopeTenantId = payload.TenantId ?? Guid.Empty;
        NotificationDispatchRecord? dispatchRecord = null;
        UserNotification? createdNotification = null;
        var alreadyDispatched = false;
        var alreadyInAppPersisted = false;
        var alreadyEmailSent = false;

        async Task PersistPhaseAsync()
        {
            var utcNow = DateTime.UtcNow;
            var existing = await dbContext.NotificationDispatchRecords.FirstOrDefaultAsync(
                r =>
                    r.ScopeTenantId == scopeTenantId
                    && r.DispatchKey == dispatchKey
                    && r.TargetUserId == targetUserId,
                ct
            );

            if (existing is { Status: NotificationDispatchStatus.Dispatched })
            {
                alreadyDispatched = true;
                dispatchRecord = existing;
                return;
            }

            createdNotification = null;

            if (existing is null)
            {
                existing = new NotificationDispatchRecord
                {
                    Id = Guid.NewGuid(),
                    TenantId = payload.TenantId,
                    ScopeTenantId = scopeTenantId,
                    DispatchKey = dispatchKey,
                    TargetUserId = targetUserId,
                    TargetType = payload.Target,
                    Category = payload.Category,
                    Status = NotificationDispatchStatus.Pending,
                    InAppDispatched = false,
                    EmailDispatched = false,
                    AttemptCount = 1,
                    CreatedAtUtc = utcNow,
                    LastAttemptAtUtc = utcNow,
                };
                dbContext.NotificationDispatchRecords.Add(existing);
            }
            else
            {
                existing.AttemptCount += 1;
                existing.LastAttemptAtUtc = utcNow;
                existing.LastError = null;
                existing.Status = NotificationDispatchStatus.Pending;
            }

            alreadyInAppPersisted = existing.InAppDispatched;
            alreadyEmailSent = existing.EmailDispatched;

            if (inAppEnabled && !existing.InAppDispatched)
            {
                createdNotification = BuildUserNotification(targetUserId, payload, utcNow);
                dbContext.UserNotifications.Add(createdNotification);
                existing.UserNotificationId = createdNotification.Id;
                existing.InAppDispatched = true;
            }

            // Persist the dispatch record atomically even on email-only or preference-suppressed paths.
            if (!shouldAttemptEmail || existing.EmailDispatched)
            {
                existing.Status = NotificationDispatchStatus.Dispatched;
                existing.DispatchedAtUtc ??= utcNow;
            }

            await dbContext.SaveChangesAsync(ct);
            dispatchRecord = existing;
        }

        try
        {
            await ExecuteWithinAtomicBoundaryAsync(dbContext, PersistPhaseAsync, ct);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            DetachTrackedNotificationChanges(dbContext);
            var existingAfterRace = await dbContext
                .NotificationDispatchRecords.AsNoTracking()
                .FirstOrDefaultAsync(
                    r =>
                        r.ScopeTenantId == scopeTenantId
                        && r.DispatchKey == dispatchKey
                        && r.TargetUserId == targetUserId,
                    ct
                );

            if (existingAfterRace is not null)
            {
                return;
            }

            throw;
        }

        if (alreadyDispatched || dispatchRecord is null)
        {
            return;
        }

        if (createdNotification is not null && !alreadyInAppPersisted && !isQuietHours)
        {
            await PushSignalRAsync(dbContext, targetUserId, createdNotification, ct);
        }

        if (shouldAttemptEmail && !alreadyEmailSent)
        {
            var (emailOk, errorMessage) = await TryEnqueueEmailNotificationAsync(
                dbContext,
                targetUserId,
                payload.Title,
                payload.Body,
                payload.Type,
                payload.Category,
                payload.ActionUrl,
                isCriticalSecurity,
                ct
            );

            dispatchRecord.LastAttemptAtUtc = DateTime.UtcNow;
            if (emailOk)
            {
                dispatchRecord.EmailDispatched = true;
                dispatchRecord.Status = NotificationDispatchStatus.Dispatched;
                dispatchRecord.DispatchedAtUtc ??= DateTime.UtcNow;
                dispatchRecord.LastError = null;
            }
            else
            {
                dispatchRecord.Status = NotificationDispatchStatus.Failed;
                dispatchRecord.LastError = Truncate(errorMessage, 500);
            }

            await dbContext.SaveChangesAsync(ct);
        }
    }

    private static async Task ExecuteWithinAtomicBoundaryAsync(
        INotificationDbContext dbContext,
        Func<Task> action,
        CancellationToken ct
    )
    {
        if (dbContext is not DbContext efDb || !efDb.Database.IsRelational())
        {
            await action();
            return;
        }

        if (efDb.Database.CurrentTransaction is not null)
        {
            await action();
            return;
        }

        await efDb
            .Database.CreateExecutionStrategy()
            .ExecuteAsync(async () =>
            {
                await using var tx = await efDb.Database.BeginTransactionAsync(ct);
                try
                {
                    await action();
                    await tx.CommitAsync(ct);
                }
                catch
                {
                    await tx.RollbackAsync(CancellationToken.None);
                    throw;
                }
            });
    }

    private static UserNotification BuildUserNotification(
        Guid targetUserId,
        NotificationPayload payload,
        DateTime createdAtUtc
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = targetUserId,
            TenantId = payload.TenantId,
            Title = payload.Title,
            Body = payload.Body,
            TitleEn = payload.TitleEn,
            TitleAr = payload.TitleAr,
            BodyEn = payload.BodyEn,
            BodyAr = payload.BodyAr,
            Type = payload.Type,
            Category = payload.Category,
            ActionUrl = payload.ActionUrl,
            MetadataJson = payload.MetadataJson,
            IsRead = false,
            CreatedAt = createdAtUtc,
        };

    private async Task PushSignalRAsync(
        INotificationDbContext dbContext,
        Guid targetUserId,
        UserNotification notification,
        CancellationToken ct
    )
    {
        var pushDto = new NotificationPushDto(
            _idEncryption.Encrypt(notification.Id),
            notification.Title,
            notification.Body,
            notification.Type.ToString(),
            notification.Category.ToString(),
            notification.ActionUrl,
            notification.CreatedAt,
            notification.TitleEn,
            notification.TitleAr,
            notification.BodyEn,
            notification.BodyAr
        );

        try
        {
            var groupName = HubGroupNames.ForNotificationUser(notification.TenantId, targetUserId);
            await _hubContext.Clients.Group(groupName).ReceiveNotification(pushDto);

            var count = await dbContext
                .UserNotifications.IgnoreQueryFilters()
                .CountAsync(
                    n =>
                        n.UserId == targetUserId
                        && !n.IsRead
                        && n.TenantId == notification.TenantId,
                    ct
                );
            await _hubContext.Clients.Group(groupName).UnreadCountUpdated(count);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to push notification via SignalR to user {UserId}",
                targetUserId
            );
        }
    }

    private static void DetachTrackedNotificationChanges(INotificationDbContext dbContext)
    {
        if (dbContext is not DbContext efDb)
        {
            return;
        }

        foreach (var entry in efDb.ChangeTracker.Entries().ToList())
        {
            if (
                entry.Entity is NotificationDispatchRecord or UserNotification
                && entry.State is EntityState.Added or EntityState.Modified
            )
            {
                entry.State = EntityState.Detached;
            }
        }
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        var message = ex.InnerException?.Message ?? ex.Message;
        return message.Contains("duplicate key", StringComparison.OrdinalIgnoreCase)
            || message.Contains("UNIQUE constraint", StringComparison.OrdinalIgnoreCase)
            || message.Contains("23505", StringComparison.OrdinalIgnoreCase)
            || message.Contains("ORA-00001", StringComparison.OrdinalIgnoreCase)
            || message.Contains("2601", StringComparison.OrdinalIgnoreCase)
            || message.Contains("2627", StringComparison.OrdinalIgnoreCase);
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
        {
            return value;
        }

        return value[..maxLength];
    }
}
