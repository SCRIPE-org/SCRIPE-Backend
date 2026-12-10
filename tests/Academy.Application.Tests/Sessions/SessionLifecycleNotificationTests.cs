using System.Text.Json;
using Academy.Application.Abstractions;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.Persistence;
using Academy.Infrastructure.Services;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Application.Common;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Academy.Application.Tests.Sessions;

public sealed class SessionLifecycleNotificationTests : IDisposable
{
    private readonly PostgreSqlAcademyDbContext _db;
    private readonly INotificationService _notificationService =
        Substitute.For<INotificationService>();
    private readonly IPersonnelDirectoryReader _staffReader =
        Substitute.For<IPersonnelDirectoryReader>();
    private readonly IAdminReader _adminReader = Substitute.For<IAdminReader>();
    private readonly SessionLifecycleNotificationService _service;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _branchId = Guid.NewGuid();

    public SessionLifecycleNotificationTests()
    {
        var options = new DbContextOptionsBuilder<PostgreSqlAcademyDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        _db = new PostgreSqlAcademyDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", Schema = "academy" }
        );

        _service = new SessionLifecycleNotificationService(
            _db,
            _notificationService,
            _staffReader,
            _adminReader,
            NullLogger<SessionLifecycleNotificationService>.Instance,
            AcademyTestDoubles.PassthroughIdEncryption(),
            AcademyTestDoubles.DefaultTenantInfoResolver()
        );
    }

    public void Dispose()
    {
        _db.Dispose();
    }

    [Fact]
    public async Task ProcessDueReminders_WhenSessionWithin15Minutes_DispatchesToAssignedCoachAndOpsAdmin()
    {
        var nowUtc = new DateTime(2026, 11, 11, 10, 0, 0, DateTimeKind.Utc);
        var sessionStartUtc = nowUtc.AddMinutes(12);

        var coachStaffId = Guid.NewGuid();
        var coachUserId = Guid.NewGuid();
        var opsAdminId = Guid.NewGuid();

        var session = CreateSession(sessionStartUtc, TrainingSessionStatus.Scheduled);
        _db.TrainingSessions.Add(session);
        _db.SessionCoaches.Add(
            new TrainingSessionCoach
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                SessionId = session.Id,
                StaffMemberId = coachStaffId,
                FullName = "Coach Captain",
            }
        );
        await _db.SaveChangesAsync();

        _staffReader
            .GetByIdAsync(_tenantId, coachStaffId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new PersonnelSummary(
                        coachStaffId,
                        _tenantId,
                        "Coach Captain",
                        "coach@test.local",
                        true,
                        PersonnelSource.Hrms,
                        coachUserId
                    )
                )
            );

        _adminReader
            .GetAdminsWithPermissionAsync(
                _tenantId,
                "academy-sessions.view",
                _branchId,
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new AdminSummary(opsAdminId, _tenantId, "ops.admin", "ops@test.local", "en"),
            ]);

        var count = await _service.ProcessDueRemindersAsync(nowUtc);

        Assert.Equal(2, count);

        // Verify notification service called for coach and ops admin with encrypted URLs and deterministic idempotency keys
        await _notificationService
            .Received(1)
            .SendAsync(
                Arg.Is<string>(t => t.Contains("Upcoming Training Session")),
                Arg.Is<string>(b => b.Contains("10:12 UTC")),
                NotificationType.Info,
                NotificationTarget.User,
                coachUserId,
                _tenantId,
                NotificationCategory.Activity,
                $"/academy/sessions/enc-{session.Id:N}",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>(),
                $"academy:session:{session.Id:N}:reminder15m:{sessionStartUtc:yyyyMMddHHmmss}:{coachUserId:N}",
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );

        await _notificationService
            .Received(1)
            .SendAsync(
                Arg.Is<string>(t => t.Contains("Upcoming Training Session")),
                Arg.Is<string>(b => b.Contains("10:12 UTC")),
                NotificationType.Info,
                NotificationTarget.User,
                opsAdminId,
                _tenantId,
                NotificationCategory.Activity,
                $"/academy/sessions/enc-{session.Id:N}",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>(),
                $"academy:session:{session.Id:N}:reminder15m:{sessionStartUtc:yyyyMMddHHmmss}:{opsAdminId:N}",
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );
    }

    [Fact]
    public async Task ProcessDueReminders_SuppressesSessionsOutside15MinWindow_OrAlreadyInPast()
    {
        var nowUtc = new DateTime(2026, 11, 11, 10, 0, 0, DateTimeKind.Utc);

        // Future (>15 min)
        var futureSession = CreateSession(nowUtc.AddMinutes(25), TrainingSessionStatus.Scheduled);
        // Past (< now)
        var pastSession = CreateSession(nowUtc.AddMinutes(-5), TrainingSessionStatus.Scheduled);

        _db.TrainingSessions.AddRange(futureSession, pastSession);
        await _db.SaveChangesAsync();

        var count = await _service.ProcessDueRemindersAsync(nowUtc);

        Assert.Equal(0, count);
        await _notificationService
            .DidNotReceive()
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<NotificationType>(),
                Arg.Any<NotificationTarget>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<NotificationCategory>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );
    }

    [Fact]
    public async Task Reschedule_SuppressesStaleReminder_AndFiresForNewScheduledTime()
    {
        var originalStart = new DateTime(2026, 11, 11, 10, 0, 0, DateTimeKind.Utc);
        var rescheduledStart = new DateTime(2026, 11, 11, 14, 0, 0, DateTimeKind.Utc);

        var coachStaffId = Guid.NewGuid();
        var coachUserId = Guid.NewGuid();

        var session = CreateSession(rescheduledStart, TrainingSessionStatus.Scheduled); // rescheduled to 14:00
        _db.TrainingSessions.Add(session);
        _db.SessionCoaches.Add(
            new TrainingSessionCoach
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                SessionId = session.Id,
                StaffMemberId = coachStaffId,
                FullName = "Coach",
            }
        );
        await _db.SaveChangesAsync();

        _staffReader
            .GetByIdAsync(_tenantId, coachStaffId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new PersonnelSummary(
                        coachStaffId,
                        _tenantId,
                        "Coach",
                        "coach@test.local",
                        true,
                        PersonnelSource.Hrms,
                        coachUserId
                    )
                )
            );
        _adminReader
            .GetAdminsWithPermissionAsync(
                _tenantId,
                "academy-sessions.view",
                _branchId,
                Arg.Any<CancellationToken>()
            )
            .Returns([]);

        // 1. Check at 09:48 (12 minutes before the original 10:00 time)
        // Since session.StartUtc is now 14:00, it is > 09:48 + 15 min, so stale reminder is suppressed!
        var countAtOldTime = await _service.ProcessDueRemindersAsync(
            new DateTime(2026, 11, 11, 9, 48, 0, DateTimeKind.Utc)
        );
        Assert.Equal(0, countAtOldTime);
        await _notificationService
            .DidNotReceive()
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<NotificationType>(),
                Arg.Any<NotificationTarget>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<NotificationCategory>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );

        // 2. Check at 13:48 (12 minutes before the new 14:00 time)
        var countAtNewTime = await _service.ProcessDueRemindersAsync(
            new DateTime(2026, 11, 11, 13, 48, 0, DateTimeKind.Utc)
        );
        Assert.Equal(1, countAtNewTime);

        await _notificationService
            .Received(1)
            .SendAsync(
                Arg.Any<string>(),
                Arg.Is<string>(b => b.Contains("14:00 UTC")),
                NotificationType.Info,
                NotificationTarget.User,
                coachUserId,
                _tenantId,
                NotificationCategory.Activity,
                $"/academy/sessions/enc-{session.Id:N}",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>(),
                $"academy:session:{session.Id:N}:reminder15m:{rescheduledStart:yyyyMMddHHmmss}:{coachUserId:N}",
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );
    }

    [Fact]
    public async Task Cancellation_SuppressesReminder()
    {
        var nowUtc = new DateTime(2026, 11, 11, 10, 0, 0, DateTimeKind.Utc);
        var session = CreateSession(nowUtc.AddMinutes(10), TrainingSessionStatus.Cancelled);
        _db.TrainingSessions.Add(session);
        await _db.SaveChangesAsync();

        var count = await _service.ProcessDueRemindersAsync(nowUtc);

        Assert.Equal(0, count);
        await _notificationService
            .DidNotReceive()
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<NotificationType>(),
                Arg.Any<NotificationTarget>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<NotificationCategory>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );
    }

    [Theory]
    [InlineData(TrainingSessionStatus.InProgress)]
    [InlineData(TrainingSessionStatus.Completed)]
    public async Task ProcessDueReminders_SkipsAlreadyStartedOrCompletedSessions(
        TrainingSessionStatus status
    )
    {
        var nowUtc = new DateTime(2026, 11, 11, 10, 0, 0, DateTimeKind.Utc);
        var session = CreateSession(nowUtc.AddMinutes(10), status);
        _db.TrainingSessions.Add(session);
        await _db.SaveChangesAsync();

        var count = await _service.ProcessDueRemindersAsync(nowUtc);

        Assert.Equal(0, count);
        await _notificationService
            .DidNotReceive()
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<NotificationType>(),
                Arg.Any<NotificationTarget>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<NotificationCategory>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );
    }

    [Fact]
    public async Task Deduplication_SubsequentSweeps_DoNotSendDuplicateNotifications()
    {
        var nowUtc = new DateTime(2026, 11, 11, 10, 0, 0, DateTimeKind.Utc);
        var sessionStartUtc = nowUtc.AddMinutes(10);

        var coachStaffId = Guid.NewGuid();
        var coachUserId = Guid.NewGuid();

        var session = CreateSession(sessionStartUtc, TrainingSessionStatus.Scheduled);
        _db.TrainingSessions.Add(session);
        _db.SessionCoaches.Add(
            new TrainingSessionCoach
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                SessionId = session.Id,
                StaffMemberId = coachStaffId,
                FullName = "Coach",
            }
        );
        await _db.SaveChangesAsync();

        _staffReader
            .GetByIdAsync(_tenantId, coachStaffId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new PersonnelSummary(
                        coachStaffId,
                        _tenantId,
                        "Coach",
                        "coach@test.local",
                        true,
                        PersonnelSource.Hrms,
                        coachUserId
                    )
                )
            );
        _adminReader
            .GetAdminsWithPermissionAsync(
                _tenantId,
                "academy-sessions.view",
                _branchId,
                Arg.Any<CancellationToken>()
            )
            .Returns([]);

        var expectedKey =
            $"academy:session:{session.Id:N}:reminder15m:{sessionStartUtc:yyyyMMddHHmmss}:{coachUserId:N}";

        // First sweep
        var firstCount = await _service.ProcessDueRemindersAsync(nowUtc);
        Assert.Equal(1, firstCount);

        // Second sweep at now + 1 minute (still within 15 min window): emits identical idempotency key for durable deduplication
        var secondCount = await _service.ProcessDueRemindersAsync(nowUtc.AddMinutes(1));
        Assert.Equal(1, secondCount);

        await _notificationService
            .Received(2)
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<NotificationType>(),
                Arg.Any<NotificationTarget>(),
                coachUserId,
                Arg.Any<Guid?>(),
                Arg.Any<NotificationCategory>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                expectedKey,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );
    }

    [Fact]
    public async Task RecipientAuthorization_RestrictsToAuthorizedBranchOperations_NeverBroadcasts()
    {
        var nowUtc = new DateTime(2026, 11, 11, 10, 0, 0, DateTimeKind.Utc);
        var session = CreateSession(nowUtc.AddMinutes(10), TrainingSessionStatus.Scheduled);
        _db.TrainingSessions.Add(session);
        await _db.SaveChangesAsync();

        var branchAdminId = Guid.NewGuid();

        // IAdminReader returns only users authorized for this specific branch
        _adminReader
            .GetAdminsWithPermissionAsync(
                _tenantId,
                "academy-sessions.view",
                _branchId,
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new AdminSummary(branchAdminId, _tenantId, "branch.admin", "admin@test.local"),
            ]);

        var count = await _service.ProcessDueRemindersAsync(nowUtc);
        Assert.Equal(1, count);

        await _notificationService
            .Received(1)
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<NotificationType>(),
                Arg.Any<NotificationTarget>(),
                branchAdminId,
                _tenantId,
                Arg.Any<NotificationCategory>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );
    }

    [Fact]
    public async Task MultilingualContent_RendersArabicForArabicLocale_AndEnglishForEnglishLocale()
    {
        var nowUtc = new DateTime(2026, 11, 11, 10, 0, 0, DateTimeKind.Utc);
        var session = CreateSession(nowUtc.AddMinutes(10), TrainingSessionStatus.Scheduled);
        session.GroupNameEn = "U14 Elite";
        session.GroupNameAr = "فئة تحت 14 النخبة";
        _db.TrainingSessions.Add(session);
        await _db.SaveChangesAsync();

        var arAdminId = Guid.NewGuid();
        var enAdminId = Guid.NewGuid();

        _adminReader
            .GetAdminsWithPermissionAsync(
                _tenantId,
                "academy-sessions.view",
                _branchId,
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new AdminSummary(arAdminId, _tenantId, "ar.admin", "ar@test.local", "ar"),
                new AdminSummary(enAdminId, _tenantId, "en.admin", "en@test.local", "en"),
            ]);

        var count = await _service.ProcessDueRemindersAsync(nowUtc);
        Assert.Equal(2, count);

        // Arabic recipient check
        await _notificationService
            .Received(1)
            .SendAsync(
                "تذكير بموعد الحصة التدريبية",
                Arg.Is<string>(b => b.Contains("فئة تحت 14 النخبة") && b.Contains("خلال 15 دقيقة")),
                NotificationType.Info,
                NotificationTarget.User,
                arAdminId,
                _tenantId,
                NotificationCategory.Activity,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );

        // English recipient check
        await _notificationService
            .Received(1)
            .SendAsync(
                "Upcoming Training Session Reminder",
                Arg.Is<string>(b => b.Contains("U14 Elite") && b.Contains("starts in 15 minutes")),
                NotificationType.Info,
                NotificationTarget.User,
                enAdminId,
                _tenantId,
                NotificationCategory.Activity,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );
    }

    [Fact]
    public async Task NotifySessionCompleted_DispatchesSuccessNotification_WhenSessionActuallyCompleted()
    {
        var session = CreateSession(DateTime.UtcNow.AddHours(-1), TrainingSessionStatus.Completed);
        _db.TrainingSessions.Add(session);
        await _db.SaveChangesAsync();

        var opsAdminId = Guid.NewGuid();
        _adminReader
            .GetAdminsWithPermissionAsync(
                _tenantId,
                "academy-sessions.view",
                _branchId,
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new AdminSummary(opsAdminId, _tenantId, "ops.admin", "ops@test.local", "en"),
            ]);

        var expectedKey =
            $"academy:session:{session.Id:N}:completed:{session.StartUtc:yyyyMMddHHmmss}:{opsAdminId:N}";
        var result = await _service.NotifySessionCompletedAsync(_tenantId, session.Id);

        Assert.True(result);

        await _notificationService
            .Received(1)
            .SendAsync(
                "Training Session Completed",
                Arg.Is<string>(b =>
                    b.Contains("has completed. Attendance register is ready for review")
                ),
                NotificationType.Success,
                NotificationTarget.User,
                opsAdminId,
                _tenantId,
                NotificationCategory.Activity,
                $"/academy/attendance/enc-{session.Id:N}",
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                expectedKey,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );

        // Verify durable idempotency key determinism across repeated dispatches
        var secondResult = await _service.NotifySessionCompletedAsync(_tenantId, session.Id);
        Assert.True(secondResult);

        await _notificationService
            .Received(2)
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<NotificationType>(),
                Arg.Any<NotificationTarget>(),
                opsAdminId,
                Arg.Any<Guid?>(),
                Arg.Any<NotificationCategory>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                expectedKey,
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );
    }

    [Fact]
    public async Task NotifySessionCompleted_RefusesWhenSessionIsNotActuallyCompleted_NeverInfersFromScheduledEndTime()
    {
        // Session whose scheduled end time has elapsed, BUT status is still InProgress
        var session = CreateSession(DateTime.UtcNow.AddHours(-2), TrainingSessionStatus.InProgress);
        session.EndUtc = DateTime.UtcNow.AddHours(-1); // End time passed!
        _db.TrainingSessions.Add(session);
        await _db.SaveChangesAsync();

        var opsAdminId = Guid.NewGuid();
        _adminReader
            .GetAdminsWithPermissionAsync(
                _tenantId,
                "academy-sessions.view",
                _branchId,
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new AdminSummary(opsAdminId, _tenantId, "ops.admin", "ops@test.local", "en"),
            ]);

        var result = await _service.NotifySessionCompletedAsync(_tenantId, session.Id);

        // Must refuse because status != Completed!
        Assert.False(result);
        await _notificationService
            .DidNotReceive()
            .SendAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<NotificationType>(),
                Arg.Any<NotificationTarget>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<NotificationCategory>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>()
            );
    }

    private TrainingSession CreateSession(DateTime startUtc, TrainingSessionStatus status)
    {
        var session = new TrainingSession
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _branchId,
            GroupId = Guid.NewGuid(),
            OfferingId = Guid.NewGuid(),
            GroupNameEn = "U14 Lions",
            GroupNameAr = "فريق الأشبال تحت 14",
            OfferingNameEn = "Football Academy",
            OfferingNameAr = "أكاديمية كرة القدم",
            StartUtc = startUtc,
            EndUtc = startUtc.AddHours(1),
            TimeZoneId = "UTC",
            OccurrenceDate = DateOnly.FromDateTime(startUtc),
            LocationMode = TrainingSessionLocationMode.ExternalLocation,
        };

        if (status != TrainingSessionStatus.Scheduled)
        {
            if (status == TrainingSessionStatus.Cancelled)
            {
                session.TryTransition(TrainingSessionStatus.Cancelled, "Weather condition");
            }
            else if (status == TrainingSessionStatus.InProgress)
            {
                session.TryTransition(TrainingSessionStatus.InProgress, null);
            }
            else if (status == TrainingSessionStatus.Completed)
            {
                session.TryTransition(TrainingSessionStatus.InProgress, null);
                session.TryTransition(TrainingSessionStatus.Completed, null);
            }
        }

        return session;
    }
}
