using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Oracle.ManagedDataAccess.Client;

namespace Academy.Infrastructure.Persistence;

public sealed class TrainingSessionStore(AcademyDbContext db) : ITrainingSessionStore
{
    public async Task<IReadOnlyList<Guid>> ListDistinctBranchIdsAsync(
        Guid tenantId,
        CancellationToken ct
    ) =>
        await db
            .TrainingSessions.AsNoTracking()
            .Where(s => s.TenantId == tenantId)
            .Select(s => s.BranchId)
            .Distinct()
            .ToListAsync(ct);

    public Task<TrainingSessionsPage> ListAsync(
        Guid tenantId,
        SessionPermissionScope scope,
        Guid? actorStaffId,
        TrainingSessionFilter filter,
        CancellationToken ct
    ) => ListAsync(tenantId, scope, actorStaffId, filter, null, ct);

    public async Task<TrainingSessionsPage> ListAsync(
        Guid tenantId,
        SessionPermissionScope scope,
        Guid? actorStaffId,
        TrainingSessionFilter filter,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        CancellationToken ct
    )
    {
        var empty = new TrainingSessionsPage([], 0, filter.Page, filter.PageSize);
        var coaches = db.SessionCoaches.AsNoTracking().Where(c => c.TenantId == tenantId);
        var query = db.TrainingSessions.AsNoTracking().Where(s => s.TenantId == tenantId);
        if (allowedBranchIds is not null)
        {
            if (
                allowedBranchIds.Count == 0
                && !(scope.AssignmentGrantsBranch && actorStaffId.HasValue)
            )
                return empty;

            query = query.Where(s =>
                allowedBranchIds.Contains(s.BranchId)
                || (
                    scope.AssignmentGrantsBranch
                    && actorStaffId.HasValue
                    && coaches.Any(c =>
                        c.SessionId == s.Id && c.StaffMemberId == actorStaffId.Value
                    )
                )
            );
        }
        else if (scope.BranchId is { } branch)
            query = query.Where(s => s.BranchId == branch);
        else if (!scope.AllBranches && !(scope.AssignmentGrantsBranch && actorStaffId.HasValue))
            return empty;

        if (scope.AssignmentOnly)
        {
            if (actorStaffId is not { } staffId)
                return empty;
            query = query.Where(s =>
                coaches.Any(c => c.SessionId == s.Id && c.StaffMemberId == staffId)
            );
        }

        if (filter.FromUtc is { } from)
            query = query.Where(s => s.EndUtc > from);
        if (filter.ToUtc is { } to)
            query = query.Where(s => s.StartUtc < to);
        if (filter.BranchId is { } branchFilter)
            query = query.Where(s => s.BranchId == branchFilter);
        if (filter.GroupId is { } group)
            query = query.Where(s => s.GroupId == group);
        if (filter.Status is { } status)
            query = query.Where(s => s.Status == status);
        if (filter.CoachStaffMemberId is { } coach)
            query = query.Where(s =>
                coaches.Any(c => c.SessionId == s.Id && c.StaffMemberId == coach)
            );

        var count = await query.CountAsync(ct);
        if (count == 0)
            return empty;

        var sessions = await query
            .OrderBy(s => s.StartUtc)
            .ThenBy(s => s.Id)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(ct);
        var ids = sessions.Select(s => s.Id).ToArray();
        var assignments = (
            await coaches.Where(c => ids.Contains(c.SessionId)).ToListAsync(ct)
        ).ToLookup(c => c.SessionId);
        return new TrainingSessionsPage(
            sessions.Select(s => s.ToDto(assignments[s.Id].Select(c => c.ToDto()))).ToArray(),
            count,
            filter.Page,
            filter.PageSize
        );
    }

    public Task<TrainingSession?> FindAsync(
        Guid tenantId,
        Guid sessionId,
        bool track,
        CancellationToken ct
    ) =>
        (
            track ? db.TrainingSessions.AsTracking() : db.TrainingSessions.AsNoTracking()
        ).SingleOrDefaultAsync(s => s.TenantId == tenantId && s.Id == sessionId, ct);

    public async Task<IReadOnlyList<TrainingSessionCoach>> CoachesAsync(
        Guid tenantId,
        Guid sessionId,
        CancellationToken ct
    ) =>
        await db
            .SessionCoaches.AsNoTracking()
            .Where(c => c.TenantId == tenantId && c.SessionId == sessionId)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Guid>> GroupCoachIdsAsync(
        Guid tenantId,
        Guid groupId,
        DateOnly date,
        CancellationToken ct
    ) =>
        await db
            .GroupCoaches.AsNoTracking()
            .Where(c =>
                c.TenantId == tenantId
                && c.GroupId == groupId
                && c.AssignedDate <= date
                && (c.UnassignedDate == null || date < c.UnassignedDate)
            )
            .Select(c => c.StaffMemberId)
            .Distinct()
            .ToListAsync(ct);

    public async Task<bool> SaveScheduleAsync(
        TrainingSession session,
        bool create,
        IReadOnlyList<SessionCoachDto> coaches,
        CancellationToken ct
    )
    {
        // Read the fence BEFORE the overlap query. EF writes the new revision and the schedule in
        // one transaction; if another writer won in between, no part of this schedule is saved.
        var tenantId = session.TenantId.GetValueOrDefault();
        if (
            !create
            && await db.Set<SessionAttendance>()
                .AnyAsync(mark => mark.TenantId == tenantId && mark.SessionId == session.Id, ct)
        )
            return false;

        var fences = db.Set<TrainingSessionSchedulingFence>();
        var fence = await fences.SingleOrDefaultAsync(
            f => f.Id == tenantId && f.TenantId == tenantId,
            ct
        );
        var selected = coaches.Select(c => c.StaffMemberId).ToArray();
        var overlap = await db
            .TrainingSessions.AsNoTracking()
            .AnyAsync(
                s =>
                    s.TenantId == session.TenantId
                    && s.Id != session.Id
                    && s.Status != TrainingSessionStatus.Cancelled
                    && s.StartUtc < session.EndUtc
                    && session.StartUtc < s.EndUtc
                    && (
                        s.GroupId == session.GroupId
                        || db.SessionCoaches.Any(c =>
                            c.TenantId == session.TenantId
                            && c.SessionId == s.Id
                            && selected.Contains(c.StaffMemberId)
                        )
                    ),
                ct
            );
        if (overlap)
            return false;

        if (fence is null)
            fences.Add(
                new TrainingSessionSchedulingFence
                {
                    Id = tenantId,
                    TenantId = tenantId,
                    Revision = 1,
                }
            );
        else
            fence.Revision++;

        if (create)
            db.TrainingSessions.Add(session);
        else
        {
            // Updating assignments also rotates the parent version, even if scalar schedule values are identical.
            db.Entry(session).Property(s => s.RowVersion).IsModified = true;
        }

        var current = create
            ? []
            : await db
                .SessionCoaches.Where(c =>
                    c.TenantId == session.TenantId && c.SessionId == session.Id
                )
                .ToListAsync(ct);
        foreach (var assignment in current)
        {
            var choice = coaches.SingleOrDefault(c => c.StaffMemberId == assignment.StaffMemberId);
            if (choice is null)
                db.SessionCoaches.Remove(assignment);
            else
            {
                assignment.FullName = choice.FullName;
                assignment.IsSubstitute = choice.IsSubstitute;
            }
        }

        foreach (
            var coach in coaches.Where(c =>
                current.All(existing => existing.StaffMemberId != c.StaffMemberId)
            )
        )
            db.SessionCoaches.Add(
                new TrainingSessionCoach
                {
                    Id = Guid.NewGuid(),
                    TenantId = session.TenantId,
                    SessionId = session.Id,
                    StaffMemberId = coach.StaffMemberId,
                    FullName = coach.FullName,
                    IsSubstitute = coach.IsSubstitute,
                }
            );

        return await SaveAsync(ct);
    }

    public Task<bool> SaveTransitionAsync(TrainingSession session, CancellationToken ct) =>
        SaveAsync(ct);

    private async Task<bool> SaveAsync(CancellationToken ct)
    {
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
            when (error.Entries.Any(e => e.Entity is TrainingSessionSchedulingFence)
                && IsUniqueViolation(error.InnerException)
            )
        {
            // Both writers observed that the tenant's fence did not exist. Its primary key
            // resolves the initial insert race the same way as the revision resolves later races.
            db.ChangeTracker.Clear();
            return false;
        }
    }

    internal static bool IsUniqueViolation(Exception? error) =>
        error switch
        {
            PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } => true,
            SqlException { Number: 2601 or 2627 } => true,
            OracleException { Number: 1 } => true,
            _ => false,
        };
}
