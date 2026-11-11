using System.Text.Json;
using Academy.Application.Abstractions;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Academy.Infrastructure.Services;

public sealed class SessionLifecycleNotificationService : ISessionLifecycleNotificationService
{
    private readonly AcademyDbContext _dbContext;
    private readonly INotificationService _notificationService;
    private readonly IStaffReader _staffReader;
    private readonly IAdminReader _adminReader;
    private readonly ILogger<SessionLifecycleNotificationService> _logger;

    public SessionLifecycleNotificationService(
        AcademyDbContext dbContext,
        INotificationService notificationService,
        IStaffReader staffReader,
        IAdminReader adminReader,
        ILogger<SessionLifecycleNotificationService> logger)
    {
        _dbContext = dbContext;
        _notificationService = notificationService;
        _staffReader = staffReader;
        _adminReader = adminReader;
        _logger = logger;
    }

    public async Task<int> ProcessDueRemindersAsync(DateTime? referenceTimeUtc = null, CancellationToken ct = default)
    {
        var nowUtc = referenceTimeUtc ?? DateTime.UtcNow;
        var windowEndUtc = nowUtc.AddMinutes(15);

        // Find candidate sessions: Scheduled, starting in (nowUtc, windowEndUtc]
        var dueSessions = await _dbContext.TrainingSessions
            .IgnoreQueryFilters()
            .Where(s => !s.IsDeleted
                        && s.Status == TrainingSessionStatus.Scheduled
                        && s.StartUtc > nowUtc
                        && s.StartUtc <= windowEndUtc)
            .ToListAsync(ct);

        if (dueSessions.Count == 0)
        {
            return 0;
        }

        var totalDispatched = 0;

        foreach (var session in dueSessions)
        {
            // Requirement 8: Check current state at delivery time
            if (session.Status != TrainingSessionStatus.Scheduled || session.StartUtc <= nowUtc)
            {
                continue;
            }

            var tenantId = session.TenantId!.Value;

            // Fetch already dispatched user IDs for this exact session and scheduled start UTC
            var alreadyDispatched = await _dbContext.SessionNotificationDispatches
                .IgnoreQueryFilters()
                .Where(d => d.TenantId == tenantId
                            && d.SessionId == session.Id
                            && d.NotificationType == "Reminder15Min"
                            && d.ScheduleStartUtc == session.StartUtc)
                .Select(d => d.TargetUserId)
                .ToListAsync(ct);

            var recipients = await ResolveRecipientsAsync(session, ct);

            foreach (var (userId, role, locale) in recipients)
            {
                if (alreadyDispatched.Contains(userId))
                {
                    continue;
                }

                var isAr = string.Equals(locale, "ar", StringComparison.OrdinalIgnoreCase);
                var groupName = isAr
                    ? (!string.IsNullOrWhiteSpace(session.GroupNameAr) ? session.GroupNameAr : session.GroupNameEn)
                    : (!string.IsNullOrWhiteSpace(session.GroupNameEn) ? session.GroupNameEn : session.GroupNameAr);

                var title = isAr
                    ? "تذكير بموعد الحصة التدريبية"
                    : "Upcoming Training Session Reminder";

                var body = isAr
                    ? $"تبدأ حصة {groupName} خلال 15 دقيقة ({session.StartUtc:HH:mm} بتوقيت UTC)"
                    : $"Training session for {groupName} starts in 15 minutes at {session.StartUtc:HH:mm} UTC.";

                var metadata = JsonSerializer.Serialize(new
                {
                    sessionId = session.Id,
                    groupId = session.GroupId,
                    branchId = session.BranchId,
                    eventType = "SessionStartReminder",
                    scheduledStartUtc = session.StartUtc,
                    titleEn = "Upcoming Training Session Reminder",
                    titleAr = "تذكير بموعد الحصة التدريبية",
                    bodyEn = $"Training session for {session.GroupNameEn} starts in 15 minutes at {session.StartUtc:HH:mm} UTC.",
                    bodyAr = $"تبدأ حصة {session.GroupNameAr} خلال 15 دقيقة ({session.StartUtc:HH:mm} بتوقيت UTC)"
                });

                var dispatch = new SessionNotificationDispatch
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    SessionId = session.Id,
                    NotificationType = "Reminder15Min",
                    TargetUserId = userId,
                    ScheduleStartUtc = session.StartUtc,
                    DispatchedAtUtc = DateTime.UtcNow,
                    RecipientRole = role,
                    Locale = isAr ? "ar" : "en",
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true
                };

                _dbContext.SessionNotificationDispatches.Add(dispatch);
                try
                {
                    await _dbContext.SaveChangesAsync(ct);
                }
                catch (DbUpdateException ex)
                {
                    _logger.LogWarning(ex, "Idempotent duplicate dispatch prevented for session {SessionId} user {UserId}", session.Id, userId);
                    continue;
                }

                await _notificationService.SendAsync(
                    title: title,
                    body: body,
                    type: NotificationType.Info,
                    target: NotificationTarget.User,
                    userId: userId,
                    tenantId: tenantId,
                    category: NotificationCategory.Activity,
                    actionUrl: $"/academy/sessions/{session.Id}",
                    metadataJson: metadata,
                    ct: ct);

                totalDispatched++;
            }
        }

        return totalDispatched;
    }

    public async Task<bool> NotifySessionCompletedAsync(Guid tenantId, Guid sessionId, CancellationToken ct = default)
    {
        var session = await _dbContext.TrainingSessions
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.TenantId == tenantId && !s.IsDeleted, ct);

        if (session is null)
        {
            return false;
        }

        // Requirement 8: Verify actual state at delivery time
        if (session.Status != TrainingSessionStatus.Completed)
        {
            return false;
        }

        var alreadyDispatched = await _dbContext.SessionNotificationDispatches
            .IgnoreQueryFilters()
            .Where(d => d.TenantId == tenantId
                        && d.SessionId == session.Id
                        && d.NotificationType == "Completed"
                        && d.ScheduleStartUtc == session.StartUtc)
            .Select(d => d.TargetUserId)
            .ToListAsync(ct);

        var recipients = await ResolveRecipientsAsync(session, ct);
        var anySent = false;

        foreach (var (userId, role, locale) in recipients)
        {
            if (alreadyDispatched.Contains(userId))
            {
                continue;
            }

            var isAr = string.Equals(locale, "ar", StringComparison.OrdinalIgnoreCase);
            var groupName = isAr
                ? (!string.IsNullOrWhiteSpace(session.GroupNameAr) ? session.GroupNameAr : session.GroupNameEn)
                : (!string.IsNullOrWhiteSpace(session.GroupNameEn) ? session.GroupNameEn : session.GroupNameAr);

            var title = isAr
                ? "اكتملت الحصة التدريبية"
                : "Training Session Completed";

            var body = isAr
                ? $"تم إكمال حصة {groupName} بنجاح. سجل الحضور جاهز للمراجعة."
                : $"Training session for {groupName} has completed. Attendance register is ready for review.";

            var metadata = JsonSerializer.Serialize(new
            {
                sessionId = session.Id,
                groupId = session.GroupId,
                branchId = session.BranchId,
                eventType = "SessionCompleted",
                scheduledStartUtc = session.StartUtc,
                titleEn = "Training Session Completed",
                titleAr = "اكتملت الحصة التدريبية",
                bodyEn = $"Training session for {session.GroupNameEn} has completed. Attendance register is ready for review.",
                bodyAr = $"تم إكمال حصة {session.GroupNameAr} بنجاح. سجل الحضور جاهز للمراجعة."
            });

            var dispatch = new SessionNotificationDispatch
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                SessionId = session.Id,
                NotificationType = "Completed",
                TargetUserId = userId,
                ScheduleStartUtc = session.StartUtc,
                DispatchedAtUtc = DateTime.UtcNow,
                RecipientRole = role,
                Locale = isAr ? "ar" : "en",
                CreatedAt = DateTime.UtcNow,
                IsActive = true
            };

            _dbContext.SessionNotificationDispatches.Add(dispatch);
            try
            {
                await _dbContext.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex)
            {
                _logger.LogWarning(ex, "Idempotent duplicate completed dispatch prevented for session {SessionId} user {UserId}", session.Id, userId);
                continue;
            }

            await _notificationService.SendAsync(
                title: title,
                body: body,
                type: NotificationType.Success,
                target: NotificationTarget.User,
                userId: userId,
                tenantId: tenantId,
                category: NotificationCategory.Activity,
                actionUrl: $"/academy/attendance/{session.Id}",
                metadataJson: metadata,
                ct: ct);

            anySent = true;
        }

        return anySent;
    }

    private async Task<IReadOnlyList<(Guid UserId, string Role, string? Locale)>> ResolveRecipientsAsync(
        TrainingSession session, CancellationToken ct)
    {
        var tenantId = session.TenantId!.Value;
        var map = new Dictionary<Guid, (string Role, string? Locale)>();

        // 1. Assigned coaches
        var coaches = await _dbContext.SessionCoaches
            .IgnoreQueryFilters()
            .Where(c => c.SessionId == session.Id && c.TenantId == tenantId && !c.IsDeleted)
            .ToListAsync(ct);

        foreach (var coach in coaches)
        {
            var staffResult = await _staffReader.GetByIdAsync(tenantId, coach.StaffMemberId, ct);
            if (staffResult.IsSuccess && staffResult.Value.IsActive && staffResult.Value.IdentityUserId.HasValue)
            {
                map[staffResult.Value.IdentityUserId.Value] = ("Coach", null);
            }
        }

        // 2. Branch operations users with session view permission
        var opsUsers = await _adminReader.GetAdminsWithPermissionAsync(
            tenantId,
            "academy-sessions.view",
            session.BranchId,
            ct);

        foreach (var admin in opsUsers)
        {
            if (!map.ContainsKey(admin.AdminId))
            {
                map[admin.AdminId] = ("Operations", admin.Locale);
            }
        }

        return map.Select(kv => (kv.Key, kv.Value.Role, kv.Value.Locale)).ToList();
    }
}
