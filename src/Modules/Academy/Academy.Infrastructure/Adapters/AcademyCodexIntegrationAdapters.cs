using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Common;
using Academy.Application.Contracts;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Academy.Infrastructure.Adapters;

/// <summary>
/// Infrastructure adapter connecting Codex S5 Training Sessions persistence
/// to the A8 Academy Analytics contract boundary.
/// </summary>
public sealed class AcademyCodexSessionAdapter : IAcademyCodexSessionContract
{
    private readonly AcademyDbContext _db;

    public AcademyCodexSessionAdapter(AcademyDbContext db)
    {
        _db = db;
    }

    public async Task<Result<IReadOnlyList<CodexTrainingSessionSummaryDto>>> GetSessionsByOfferingAsync(
        Guid tenantId,
        Guid offeringId,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct = default)
    {
        var sessions = await _db.TrainingSessions.AsNoTracking()
            .Where(s => s.TenantId == tenantId &&
                        s.OfferingId == offeringId &&
                        s.StartUtc >= fromUtc &&
                        s.StartUtc <= toUtc)
            .OrderBy(s => s.StartUtc)
            .ToListAsync(ct);

        if (sessions.Count == 0)
        {
            return Result.Success<IReadOnlyList<CodexTrainingSessionSummaryDto>>(
                Array.Empty<CodexTrainingSessionSummaryDto>());
        }

        var sessionIds = sessions.Select(s => s.Id).ToList();
        var coaches = await _db.SessionCoaches.AsNoTracking()
            .Where(c => c.TenantId == tenantId && sessionIds.Contains(c.SessionId))
            .ToListAsync(ct);

        var coachesBySession = coaches.GroupBy(c => c.SessionId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var groupIds = sessions.Select(s => s.GroupId).Distinct().ToList();
        var memberships = await _db.GroupMemberships.AsNoTracking()
            .Where(m => m.TenantId == tenantId &&
                        groupIds.Contains(m.GroupId) &&
                        m.Status == GroupMembershipStatus.Active)
            .ToListAsync(ct);

        var dtos = sessions.Select(s =>
        {
            var sessionCoaches = coachesBySession.GetValueOrDefault(s.Id, new List<TrainingSessionCoach>());
            var primaryCoach = sessionCoaches.FirstOrDefault(c => !c.IsSubstitute)?.StaffMemberId
                ?? sessionCoaches.FirstOrDefault()?.StaffMemberId
                ?? Guid.Empty;

            var athleteCount = memberships.Count(m =>
                m.GroupId == s.GroupId &&
                m.StartDate <= s.OccurrenceDate &&
                (!m.EndDate.HasValue || m.EndDate.Value >= s.OccurrenceDate));

            return new CodexTrainingSessionSummaryDto(
                SessionId: s.Id,
                OfferingId: s.OfferingId,
                GroupId: s.GroupId,
                LocationId: s.LocationMode == TrainingSessionLocationMode.ExternalLocation ? s.ExternalLocationId : null,
                StartTimeUtc: DateTime.SpecifyKind(s.StartUtc, DateTimeKind.Utc),
                EndTimeUtc: DateTime.SpecifyKind(s.EndUtc, DateTimeKind.Utc),
                Status: s.Status.ToString(),
                ScheduledAthleteCount: athleteCount,
                PrimaryCoachStaffId: primaryCoach
            );
        }).ToList();

        return Result.Success<IReadOnlyList<CodexTrainingSessionSummaryDto>>(dtos);
    }

    public async Task<Result<CodexCoachWorkloadSummaryDto>> GetCoachWorkloadAsync(
        Guid tenantId,
        Guid coachStaffId,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct = default)
    {
        var sessionIds = await _db.SessionCoaches.AsNoTracking()
            .Where(c => c.TenantId == tenantId && c.StaffMemberId == coachStaffId)
            .Select(c => c.SessionId)
            .Distinct()
            .ToListAsync(ct);

        var sessions = await _db.TrainingSessions.AsNoTracking()
            .Where(s => s.TenantId == tenantId &&
                        sessionIds.Contains(s.Id) &&
                        s.StartUtc >= fromUtc &&
                        s.StartUtc <= toUtc)
            .ToListAsync(ct);

        var scheduledCount = sessions.Count;
        var completedCount = sessions.Count(s => s.Status == TrainingSessionStatus.Completed);
        var totalHours = (decimal)sessions.Sum(s => (s.EndUtc - s.StartUtc).TotalHours);

        var dto = new CodexCoachWorkloadSummaryDto(
            CoachStaffId: coachStaffId,
            TotalSessionsScheduled: scheduledCount,
            TotalSessionsCompleted: completedCount,
            TotalWorkloadHours: Math.Round(totalHours, 2),
            FromUtc: fromUtc,
            ToUtc: toUtc
        );

        return Result<CodexCoachWorkloadSummaryDto>.Success(dto);
    }
}

/// <summary>
/// Infrastructure adapter connecting Codex S6 Session Attendance persistence
/// to the A8 Academy Analytics contract boundary.
/// </summary>
public sealed class AcademyCodexAttendanceAdapter : IAcademyCodexAttendanceContract
{
    private readonly AcademyDbContext _db;

    public AcademyCodexAttendanceAdapter(AcademyDbContext db)
    {
        _db = db;
    }

    public async Task<Result<CodexAttendanceRateSummaryDto>> GetAttendanceRatesByGroupAsync(
        Guid tenantId,
        Guid groupId,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct = default)
    {
        var sessionIds = await _db.TrainingSessions.AsNoTracking()
            .Where(s => s.TenantId == tenantId &&
                        s.GroupId == groupId &&
                        s.StartUtc >= fromUtc &&
                        s.StartUtc <= toUtc)
            .Select(s => s.Id)
            .ToListAsync(ct);

        if (sessionIds.Count == 0)
        {
            return Result<CodexAttendanceRateSummaryDto>.Success(new CodexAttendanceRateSummaryDto(
                GroupId: groupId,
                TotalExpectedEntries: 0,
                PresentEntries: 0,
                AbsentEntries: 0,
                ExcusedEntries: 0,
                AttendanceRatePercent: 0m,
                FromUtc: fromUtc,
                ToUtc: toUtc
            ));
        }

        var attendanceRecords = await _db.SessionAttendances.AsNoTracking()
            .Where(a => a.TenantId == tenantId && sessionIds.Contains(a.SessionId))
            .ToListAsync(ct);

        var totalExpected = attendanceRecords.Count;
        var presentCount = attendanceRecords.Count(a => a.Status == AttendanceStatus.Present || a.Status == AttendanceStatus.Late);
        var absentCount = attendanceRecords.Count(a => a.Status == AttendanceStatus.AbsentUnexcused);
        var excusedCount = attendanceRecords.Count(a => a.Status == AttendanceStatus.AbsentExcused || a.Status == AttendanceStatus.Medical);
        var ratePercent = totalExpected > 0 ? Math.Round((decimal)presentCount * 100m / totalExpected, 1) : 0m;

        return Result<CodexAttendanceRateSummaryDto>.Success(new CodexAttendanceRateSummaryDto(
            GroupId: groupId,
            TotalExpectedEntries: totalExpected,
            PresentEntries: presentCount,
            AbsentEntries: absentCount,
            ExcusedEntries: excusedCount,
            AttendanceRatePercent: ratePercent,
            FromUtc: fromUtc,
            ToUtc: toUtc
        ));
    }
}
