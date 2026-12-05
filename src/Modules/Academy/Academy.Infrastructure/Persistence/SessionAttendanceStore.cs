using System.Text.Json;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Academy.Infrastructure.Persistence;

/// <summary>Academy-local roster reads and atomic attendance, receipt, and audit writes.</summary>
public sealed class SessionAttendanceStore(AcademyDbContext db) : ISessionAttendanceStore
{
    public async Task<IReadOnlyList<AttendanceRow>> RegisterAsync(
        TrainingSession session,
        CancellationToken ct
    )
    {
        var marks = await ForSession(session.TenantId!.Value, session.Id)
            .AsNoTracking()
            .ToListAsync(ct);
        var marksByAthlete = marks.ToDictionary(mark => mark.AthleteId);
        var eligible = EligibleAthleteIds(session);
        var ids = eligible.Union(
            ForSession(session.TenantId.Value, session.Id).Select(mark => mark.AthleteId)
        );
        // Project only display names. The scope comes from the occurrence, not the athlete's current primary branch.
        var names = await db
            .Athletes.AsNoTracking()
            .Where(athlete => athlete.TenantId == session.TenantId && ids.Contains(athlete.Id))
            .Select(athlete => new
            {
                athlete.Id,
                athlete.FirstNameEn,
                athlete.LastNameEn,
                athlete.FirstNameAr,
                athlete.LastNameAr,
                IsEligible = eligible.Contains(athlete.Id),
            })
            .ToListAsync(ct);
        var rows = names
            .Select(name => new AttendanceRow(
                name.Id,
                $"{name.FirstNameEn} {name.LastNameEn}".Trim(),
                $"{name.FirstNameAr} {name.LastNameAr}".Trim(),
                name.IsEligible,
                marksByAthlete.GetValueOrDefault(name.Id)?.ToDto()
            ))
            .ToList();
        var visible = names.Select(name => name.Id).ToHashSet();
        rows.AddRange(
            marks
                .Where(mark => !visible.Contains(mark.AthleteId))
                .Select(mark => new AttendanceRow(
                    mark.AthleteId,
                    "Former participant",
                    "مشارك سابق",
                    false,
                    mark.ToDto()
                ))
        );
        return rows.OrderBy(row => row.DisplayNameEn, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.AthleteId)
            .ToArray();
    }

    public async Task<bool> CanRecordAllAsync(
        TrainingSession session,
        Guid[] athleteIds,
        CancellationToken ct
    )
    {
        var current = ForSession(session.TenantId!.Value, session.Id);
        var eligible = EligibleAthleteIds(session)
            .Where(id => athleteIds.Contains(id) && !current.Any(mark => mark.AthleteId == id));
        return await eligible.CountAsync(ct) == athleteIds.Length;
    }

    public Task<SessionAttendance?> FindAsync(
        Guid tenant,
        Guid sessionId,
        Guid athleteId,
        bool track,
        CancellationToken ct
    )
    {
        var entries = ForSession(tenant, sessionId);
        return (track ? entries.AsTracking() : entries.AsNoTracking()).SingleOrDefaultAsync(
            mark => mark.AthleteId == athleteId,
            ct
        );
    }

    public async Task<IReadOnlyList<AttendanceHistoryEntry>> HistoryAsync(
        Guid tenant,
        Guid sessionId,
        Guid athleteId,
        CancellationToken ct
    )
    {
        var history = await db.Set<AttendanceCorrection>()
            .AsNoTracking()
            .Where(row =>
                row.TenantId == tenant && row.SessionId == sessionId && row.AthleteId == athleteId
            )
            .OrderByDescending(row => row.ChangedAtUtc)
            .ThenByDescending(row => row.Id)
            .ToListAsync(ct);
        return history
            .Select(row => new AttendanceHistoryEntry(
                row.ActorId,
                DateTime.SpecifyKind(row.ChangedAtUtc, DateTimeKind.Utc),
                row.Reason,
                JsonSerializer.Deserialize<AttendanceRecord>(row.BeforeJson)!,
                JsonSerializer.Deserialize<AttendanceRecord>(row.AfterJson)!
            ))
            .ToArray();
    }

    public Task<bool> SaveBulkAsync(
        TrainingSession session,
        IReadOnlyList<SessionAttendance> entries,
        CancellationToken ct
    )
    {
        db.Set<SessionAttendance>().AddRange(entries);
        return SaveAsync(session, ct);
    }

    public Task<bool> SaveCorrectionAsync(
        TrainingSession session,
        AttendanceCorrection correction,
        CancellationToken ct
    )
    {
        db.Set<AttendanceCorrection>().Add(correction);
        return SaveAsync(session, ct);
    }

    private IQueryable<SessionAttendance> ForSession(Guid tenant, Guid sessionId) =>
        db.Set<SessionAttendance>()
            .Where(mark => mark.TenantId == tenant && mark.SessionId == sessionId);

    private IQueryable<Guid> EligibleAthleteIds(TrainingSession session) =>
        (
            from member in db.GroupMemberships.AsNoTracking()
            join enrollment in db.Enrollments.AsNoTracking()
                on member.EnrollmentId equals enrollment.Id
            join athlete in db.Athletes.AsNoTracking() on member.AthleteId equals athlete.Id
            where
                member.TenantId == session.TenantId
                && member.GroupId == session.GroupId
                && member.StartDate <= session.OccurrenceDate
                && (
                    (member.Status == GroupMembershipStatus.Active && member.EndDate == null)
                    || (member.EndDate != null && session.OccurrenceDate < member.EndDate)
                )
                && enrollment.TenantId == session.TenantId
                && enrollment.OfferingId == session.OfferingId
                && enrollment.AthleteId == member.AthleteId
                && enrollment.EnrollmentDate <= session.OccurrenceDate
                && enrollment.Status == EnrollmentStatus.Active
                && athlete.TenantId == session.TenantId
            select member.AthleteId
        ).Distinct();

    private async Task<bool> SaveAsync(TrainingSession session, CancellationToken ct)
    {
        // Advance the parent stamp in the same transaction to guard against concurrent cancellation,
        // rescheduling, reassignment, and register writes. Stale transactions leave no receipt or audit.
        db.Entry(session).Property(row => row.RowVersion).IsModified = true;
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return false;
        }
        catch (DbUpdateException error)
            when (error.Entries.Any(entry => entry.Entity is SessionAttendance)
                && TrainingSessionStore.IsUniqueViolation(error.InnerException)
            )
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
