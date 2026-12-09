using System.Text.Json;
using Academy.Application.Abstractions;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Academy.Infrastructure.Services;

/// <summary>
/// Dispatches Academy training session reminder and completion notifications via Core
/// <see cref="INotificationService"/> with atomic idempotency keys, fail-closed active-tenant gating,
/// and encrypted wire identifiers.
/// </summary>
public sealed class SessionLifecycleNotificationService : ISessionLifecycleNotificationService
{
    private readonly AcademyDbContext _dbContext;
    private readonly INotificationService _notificationService;
    private readonly IPersonnelDirectoryReader _personnelDirectory;
    private readonly IAdminReader _adminReader;
    private readonly ILogger<SessionLifecycleNotificationService> _logger;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ITenantInfoResolver _tenantInfoResolver;

    public SessionLifecycleNotificationService(
        AcademyDbContext dbContext,
        INotificationService notificationService,
        IPersonnelDirectoryReader personnelDirectory,
        IAdminReader adminReader,
        ILogger<SessionLifecycleNotificationService> logger,
        IIdEncryptionService idEncryption,
        ITenantInfoResolver tenantInfoResolver
    )
    {
        _dbContext = dbContext;
        _notificationService = notificationService;
        _personnelDirectory = personnelDirectory;
        _adminReader = adminReader;
        _logger = logger;
        _idEncryption = idEncryption ?? throw new ArgumentNullException(nameof(idEncryption));
        _tenantInfoResolver = tenantInfoResolver
            ?? throw new ArgumentNullException(nameof(tenantInfoResolver));
    }

    public async Task<int> ProcessDueRemindersAsync(
        DateTime? referenceTimeUtc = null,
        CancellationToken ct = default
    )
    {
        var nowUtc = referenceTimeUtc ?? DateTime.UtcNow;
        var windowEndUtc = nowUtc.AddMinutes(15);

        var dueSessions = await _dbContext
            .TrainingSessions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s =>
                !s.IsDeleted
                && s.TenantId.HasValue
                && s.Status == TrainingSessionStatus.Scheduled
                && s.StartUtc > nowUtc
                && s.StartUtc <= windowEndUtc
            )
            .ToListAsync(ct);

        if (dueSessions.Count == 0)
        {
            return 0;
        }

        var tenantActiveCache = new Dictionary<Guid, bool>();
        var totalDispatched = 0;

        foreach (var session in dueSessions)
        {
            if (
                session.Status != TrainingSessionStatus.Scheduled
                || session.StartUtc <= nowUtc
                || !session.TenantId.HasValue
            )
            {
                continue;
            }

            var tenantId = session.TenantId.Value;
            if (!await IsTenantActiveAsync(tenantId, tenantActiveCache, ct))
            {
                continue;
            }

            var encryptedSessionId = EncryptId(session.Id);
            var encryptedGroupId = EncryptId(session.GroupId);
            var encryptedBranchId = EncryptId(session.BranchId);

            var groupNameEn = !string.IsNullOrWhiteSpace(session.GroupNameEn)
                ? session.GroupNameEn
                : session.GroupNameAr;
            var groupNameAr = !string.IsNullOrWhiteSpace(session.GroupNameAr)
                ? session.GroupNameAr
                : session.GroupNameEn;

            const string titleEn = "Upcoming Training Session Reminder";
            const string titleAr = "تذكير بموعد الحصة التدريبية";
            var bodyEn =
                $"Training session for {groupNameEn} starts in 15 minutes at {session.StartUtc:HH:mm} UTC.";
            var bodyAr =
                $"تبدأ حصة {groupNameAr} خلال 15 دقيقة ({session.StartUtc:HH:mm} بتوقيت UTC)";

            var metadata = JsonSerializer.Serialize(
                new
                {
                    sessionId = encryptedSessionId,
                    groupId = encryptedGroupId,
                    branchId = encryptedBranchId,
                    eventType = "SessionStartReminder",
                    scheduledStartUtc = session.StartUtc,
                }
            );

            var recipients = await ResolveRecipientsAsync(session, ct);
            foreach (var (userId, _, locale) in recipients)
            {
                var isAr = string.Equals(locale, "ar", StringComparison.OrdinalIgnoreCase);
                var idempotencyKey =
                    $"academy:session:{session.Id:N}:reminder15m:{session.StartUtc:yyyyMMddHHmmss}:{userId:N}";

                await _notificationService.SendAsync(
                    title: isAr ? titleAr : titleEn,
                    body: isAr ? bodyAr : bodyEn,
                    type: NotificationType.Info,
                    target: NotificationTarget.User,
                    userId: userId,
                    tenantId: tenantId,
                    category: NotificationCategory.Activity,
                    actionUrl: $"/academy/sessions/{encryptedSessionId}",
                    metadataJson: metadata,
                    ct: ct,
                    idempotencyKey: idempotencyKey,
                    titleEn: titleEn,
                    titleAr: titleAr,
                    bodyEn: bodyEn,
                    bodyAr: bodyAr
                );

                totalDispatched++;
            }
        }

        return totalDispatched;
    }

    public async Task<bool> NotifySessionCompletedAsync(
        Guid tenantId,
        Guid sessionId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || sessionId == Guid.Empty)
        {
            return false;
        }

        if (!await IsTenantActiveAsync(tenantId, null, ct))
        {
            return false;
        }

        var session = await _dbContext
            .TrainingSessions.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                s => s.Id == sessionId && s.TenantId == tenantId && !s.IsDeleted,
                ct
            );

        if (session is null || session.Status != TrainingSessionStatus.Completed)
        {
            return false;
        }

        var encryptedSessionId = EncryptId(session.Id);
        var encryptedGroupId = EncryptId(session.GroupId);
        var encryptedBranchId = EncryptId(session.BranchId);

        var groupNameEn = !string.IsNullOrWhiteSpace(session.GroupNameEn)
            ? session.GroupNameEn
            : session.GroupNameAr;
        var groupNameAr = !string.IsNullOrWhiteSpace(session.GroupNameAr)
            ? session.GroupNameAr
            : session.GroupNameEn;

        const string titleEn = "Training Session Completed";
        const string titleAr = "اكتملت الحصة التدريبية";
        var bodyEn =
            $"Training session for {groupNameEn} has completed. Attendance register is ready for review.";
        var bodyAr = $"تم إكمال حصة {groupNameAr} بنجاح. سجل الحضور جاهز للمراجعة.";

        var metadata = JsonSerializer.Serialize(
            new
            {
                sessionId = encryptedSessionId,
                groupId = encryptedGroupId,
                branchId = encryptedBranchId,
                eventType = "SessionCompleted",
                scheduledStartUtc = session.StartUtc,
            }
        );

        var recipients = await ResolveRecipientsAsync(session, ct);
        var anySent = false;

        foreach (var (userId, _, locale) in recipients)
        {
            var isAr = string.Equals(locale, "ar", StringComparison.OrdinalIgnoreCase);
            var idempotencyKey =
                $"academy:session:{session.Id:N}:completed:{session.StartUtc:yyyyMMddHHmmss}:{userId:N}";

            await _notificationService.SendAsync(
                title: isAr ? titleAr : titleEn,
                body: isAr ? bodyAr : bodyEn,
                type: NotificationType.Success,
                target: NotificationTarget.User,
                userId: userId,
                tenantId: tenantId,
                category: NotificationCategory.Activity,
                actionUrl: $"/academy/attendance/{encryptedSessionId}",
                metadataJson: metadata,
                ct: ct,
                idempotencyKey: idempotencyKey,
                titleEn: titleEn,
                titleAr: titleAr,
                bodyEn: bodyEn,
                bodyAr: bodyAr
            );

            anySent = true;
        }

        return anySent;
    }

    private string EncryptId(Guid id) => _idEncryption.Encrypt(id);

    private async Task<bool> IsTenantActiveAsync(
        Guid tenantId,
        Dictionary<Guid, bool>? cache,
        CancellationToken ct
    )
    {
        if (cache is not null && cache.TryGetValue(tenantId, out var cached))
        {
            return cached;
        }

        var info = await _tenantInfoResolver.GetByIdAsync(tenantId, ct);
        var isActive = info is { IsActive: true, IsSuspended: false, IsDeleted: false };
        if (!isActive)
        {
            _logger.LogDebug(
                "Skipping Academy session notification for inactive/suspended tenant {TenantId}",
                tenantId
            );
        }

        if (cache is not null)
        {
            cache[tenantId] = isActive;
        }

        return isActive;
    }

    private async Task<
        IReadOnlyList<(Guid UserId, string Role, string? Locale)>
    > ResolveRecipientsAsync(TrainingSession session, CancellationToken ct)
    {
        var tenantId = session.TenantId!.Value;
        var map = new Dictionary<Guid, (string Role, string? Locale)>();

        var coaches = await _dbContext
            .SessionCoaches.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.SessionId == session.Id && c.TenantId == tenantId && !c.IsDeleted)
            .ToListAsync(ct);

        foreach (var coach in coaches)
        {
            var staffResult = await _personnelDirectory.GetByIdAsync(
                tenantId,
                coach.StaffMemberId,
                ct
            );
            if (
                staffResult.IsSuccess
                && staffResult.Value.IsActive
                && staffResult.Value.IdentityUserId.HasValue
            )
            {
                map[staffResult.Value.IdentityUserId.Value] = ("Coach", null);
            }
        }

        var opsUsers = await _adminReader.GetAdminsWithPermissionAsync(
            tenantId,
            "academy-sessions.view",
            session.BranchId,
            ct
        );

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
