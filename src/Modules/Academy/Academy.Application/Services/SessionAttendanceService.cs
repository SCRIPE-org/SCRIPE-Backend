using System.Security.Cryptography;
using System.Text.Json;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Application.Common;
using Microsoft.Extensions.Localization;

namespace Academy.Application.Services;

/// <summary>Coordinates scoped attendance, durable bulk replay and authorized corrections.</summary>
public sealed class SessionAttendanceService(
    ICurrentUser user,
    IPersonnelDirectoryReader staff,
    IDateTimeProvider clock,
    ITrainingSessionStore sessions,
    ISessionAttendanceStore attendance,
    IStringLocalizer<SessionAttendanceService> messages,
    IOperationalScopeAccessResolver scopeResolver
)
{
    private const int MaxBulkSize = 200;
    private const int MaxReasonLength = 500;

    public async Task<Result<TrainingSessionsPage>> ListAsync(
        TrainingSessionFilter filter,
        CancellationToken ct
    )
    {
        if (!HasGrant(AttendanceAccessPolicy.View))
            return Denied();
        if (!filter.IsValid())
            return Invalid("filter");

        var tenant = user.TenantId!.Value;
        var scope = AttendanceAccessPolicy.GetScope(user, AttendanceAccessPolicy.View);
        var staffId =
            (scope.AssignmentOnly || scope.AssignmentGrantsBranch) ? await StaffIdAsync(ct) : null;
        IReadOnlyCollection<Guid>? allowedBranches = null;
        if (!user.IsSystemProtectedAdmin)
        {
            var distinctBranches = await sessions.ListDistinctBranchIdsAsync(tenant, ct);
            allowedBranches =
                distinctBranches.Count == 0
                    ? Array.Empty<Guid>()
                    : await scopeResolver.GetAccessibleBranchIdsAsync(
                        tenant,
                        distinctBranches,
                        "branches.scope-override",
                        ct
                    );
        }

        return await sessions.ListAsync(tenant, scope, staffId, filter, allowedBranches, ct);
    }

    public async Task<Result<AttendanceRegister>> GetAsync(Guid sessionId, CancellationToken ct)
    {
        var authorized = await AuthorizeAsync(sessionId, AttendanceAccessPolicy.View, false, ct);
        if (authorized.IsFailure)
            return authorized.Error;
        var (session, coaches, assigned, hasBranchAccess) = authorized.Value;

        var allowsWrites = IsWritable(session);
        return new AttendanceRegister(
            session.ToDto(coaches.Select(c => c.ToDto())),
            allowsWrites
                && CanAccessAuthorized(
                    session,
                    AttendanceAccessPolicy.Record,
                    assigned,
                    hasBranchAccess
                ),
            allowsWrites
                && CanAccessAuthorized(
                    session,
                    AttendanceAccessPolicy.Override,
                    assigned,
                    hasBranchAccess
                ),
            await attendance.RegisterAsync(session, ct)
        );
    }

    public async Task<Result<IReadOnlyList<AttendanceHistoryEntry>>> HistoryAsync(
        Guid sessionId,
        Guid athleteId,
        CancellationToken ct
    )
    {
        var authorized = await AuthorizeAsync(sessionId, AttendanceAccessPolicy.View, false, ct);
        if (authorized.IsFailure)
            return authorized.Error;
        var tenant = authorized.Value.Session.TenantId!.Value;
        if (await attendance.FindAsync(tenant, sessionId, athleteId, false, ct) is null)
            return Missing();
        return Result.Success(await attendance.HistoryAsync(tenant, sessionId, athleteId, ct));
    }

    public async Task<Result<BulkAttendanceResponse>> RecordAsync(
        Guid sessionId,
        BulkAttendanceRequest request,
        CancellationToken ct
    )
    {
        var authorized = await AuthorizeAsync(sessionId, AttendanceAccessPolicy.Record, true, ct);
        if (authorized.IsFailure)
            return authorized.Error;
        var session = authorized.Value.Session;
        var tenant = session.TenantId!.Value;
        var actor = user.Id!.Value;

        if (
            !IsValidVersion(request.ExpectedSessionVersion)
            || request.Entries is not { Count: >= 1 and <= MaxBulkSize }
        )
            return Invalid("bulkRequest");

        var marks = new SortedDictionary<Guid, Mark>();
        foreach (var entry in request.Entries)
        {
            if (entry is null || entry.AthleteId == Guid.Empty)
                return Invalid("athlete");
            var mark = ValidateMark(entry.Status, entry.Reason);
            if (mark.IsFailure)
                return mark.Error;
            if (!marks.TryAdd(entry.AthleteId, mark.Value))
                return Invalid("duplicateAthlete");
        }

        if (!IsWritable(session))
            return Conflict("sessionClosed");
        if (!VersionMatches(session, request.ExpectedSessionVersion))
            return Conflict("conflict");

        if (!await attendance.CanRecordAllAsync(session, marks.Keys.ToArray(), ct))
            return Conflict("rosterConflict");

        var now = RecordedTime();
        var entries = new List<SessionAttendance>(marks.Count);
        foreach (var (athleteId, mark) in marks)
        {
            var entry = new SessionAttendance
            {
                Id = Guid.NewGuid(),
                TenantId = tenant,
                SessionId = sessionId,
                AthleteId = athleteId,
            };
            entry.Record(mark.Status, mark.Reason, actor, now);
            entries.Add(entry);
        }

        var response = new BulkAttendanceResponse(entries.Select(entry => entry.ToDto()).ToArray());
        if (await attendance.SaveBulkAsync(session, entries, ct))
            return response;

        return Conflict("conflict");
    }

    public async Task<Result<AttendanceRecord>> CorrectAsync(
        Guid sessionId,
        Guid athleteId,
        CorrectAttendanceRequest request,
        CancellationToken ct
    )
    {
        var authorized = await AuthorizeAsync(sessionId, AttendanceAccessPolicy.Override, true, ct);
        if (authorized.IsFailure)
            return authorized.Error;
        var session = authorized.Value.Session;
        if (!IsWritable(session))
            return Conflict("sessionClosed");

        if (
            !IsValidVersion(request.ExpectedSessionVersion)
            || !Guid.TryParseExact(request.ExpectedVersion, "D", out var version)
        )
            return Invalid("expectedVersion");
        if (!VersionMatches(session, request.ExpectedSessionVersion))
            return Conflict("conflict");

        var correctionReason = request.CorrectionReason?.Trim();
        if (string.IsNullOrEmpty(correctionReason) || correctionReason.Length > MaxReasonLength)
            return Invalid("correctionReason");
        var mark = ValidateMark(request.Status, request.Reason);
        if (mark.IsFailure)
            return mark.Error;

        var tenant = session.TenantId!.Value;
        var current = await attendance.FindAsync(tenant, sessionId, athleteId, true, ct);
        if (current is null)
            return Missing();
        if (current.RowVersion != version)
            return Conflict("conflict");
        if (current.Status == mark.Value.Status && current.Reason == mark.Value.Reason)
            return Invalid("noChange");

        var before = current.ToDto();
        var actor = user.Id!.Value;
        var now = RecordedTime();
        current.Record(mark.Value.Status, mark.Value.Reason, actor, now);
        var after = current.ToDto();
        var correction = new AttendanceCorrection
        {
            Id = Guid.NewGuid(),
            TenantId = tenant,
            SessionId = sessionId,
            AthleteId = athleteId,
            ActorId = actor,
            ChangedAtUtc = now,
            Reason = correctionReason,
            BeforeJson = JsonSerializer.Serialize(before),
            AfterJson = JsonSerializer.Serialize(after),
        };
        if (!await attendance.SaveCorrectionAsync(session, correction, ct))
            return Conflict("conflict");
        return after;
    }

    private async Task<Result<AuthorizedSession>> AuthorizeAsync(
        Guid sessionId,
        string permission,
        bool track,
        CancellationToken ct
    )
    {
        if (!HasGrant(AttendanceAccessPolicy.View) || !HasGrant(permission))
            return Denied();
        var tenant = user.TenantId!.Value;
        var session = await sessions.FindAsync(tenant, sessionId, track, ct);
        if (session is null || session.TenantId != tenant || session.BranchId == Guid.Empty)
            return Missing();

        var viewScope = AttendanceAccessPolicy.GetScope(user, AttendanceAccessPolicy.View);
        var actionScope = AttendanceAccessPolicy.GetScope(user, permission);
        var recordScope = AttendanceAccessPolicy.GetScope(user, AttendanceAccessPolicy.Record);
        var overrideScope = AttendanceAccessPolicy.GetScope(user, AttendanceAccessPolicy.Override);

        var coaches = await sessions.CoachesAsync(tenant, sessionId, ct);
        // Also resolve assignment on read so the register reflects action-specific own/branch-grant scopes.
        var needsStaff =
            viewScope.AssignmentOnly
            || actionScope.AssignmentOnly
            || viewScope.AssignmentGrantsBranch
            || actionScope.AssignmentGrantsBranch
            || (
                permission == AttendanceAccessPolicy.View
                && (
                    (
                        HasGrant(AttendanceAccessPolicy.Record)
                        && (recordScope.AssignmentOnly || recordScope.AssignmentGrantsBranch)
                    )
                    || (
                        HasGrant(AttendanceAccessPolicy.Override)
                        && (overrideScope.AssignmentOnly || overrideScope.AssignmentGrantsBranch)
                    )
                )
            );
        var staffId = needsStaff ? await StaffIdAsync(ct) : null;
        var assigned = staffId.HasValue && coaches.Any(c => c.StaffMemberId == staffId);
        if ((viewScope.AssignmentOnly || actionScope.AssignmentOnly) && !assigned)
            return Missing();

        var hasBranchAccess =
            user.IsSystemProtectedAdmin
            || await scopeResolver.CanAccessBranchAsync(
                tenant,
                session.BranchId,
                "branches.scope-override",
                ct
            );
        if (
            !hasBranchAccess
            && !(assigned && viewScope.AssignmentGrantsBranch && actionScope.AssignmentGrantsBranch)
        )
            return Missing();

        return new AuthorizedSession(session, coaches, assigned, hasBranchAccess);
    }

    private bool HasGrant(string permission) =>
        user.TenantId is { } tenant
        && tenant != Guid.Empty
        && user.Id is { } actor
        && actor != Guid.Empty
        && user.HasPermission(permission);

    private bool CanAccessAuthorized(
        TrainingSession session,
        string permission,
        bool assigned,
        bool hasBranchAccess
    )
    {
        if (
            session.TenantId != user.TenantId
            || session.BranchId == Guid.Empty
            || !HasGrant(permission)
        )
            return false;

        var permScope = AttendanceAccessPolicy.GetScope(user, permission);
        return (!permScope.AssignmentOnly || assigned)
            && (hasBranchAccess || (assigned && permScope.AssignmentGrantsBranch));
    }

    private Task<Guid?> StaffIdAsync(CancellationToken ct) =>
        staff.GetActivePersonnelIdForUserAsync(user.TenantId!.Value, user.Id!.Value, ct);

    private Result<Mark> ValidateMark(string? status, string? reason)
    {
        var code = status switch
        {
            nameof(AttendanceStatus.Present) => AttendanceStatus.Present,
            nameof(AttendanceStatus.Late) => AttendanceStatus.Late,
            nameof(AttendanceStatus.AbsentExcused) => AttendanceStatus.AbsentExcused,
            nameof(AttendanceStatus.AbsentUnexcused) => AttendanceStatus.AbsentUnexcused,
            nameof(AttendanceStatus.Medical) => AttendanceStatus.Medical,
            nameof(AttendanceStatus.Remote) => AttendanceStatus.Remote,
            _ => AttendanceStatus.Scheduled,
        };
        if (code == AttendanceStatus.Scheduled)
            return Invalid("status");

        var normalized = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (
            normalized?.Length > MaxReasonLength
            || (
                normalized is null
                && code is AttendanceStatus.AbsentExcused or AttendanceStatus.Medical
            )
        )
            return Invalid("reason");
        return new Mark(code, normalized);
    }

    private DateTime RecordedTime()
    {
        var now = clock.UtcNow;
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }

    private static bool IsWritable(TrainingSession session) =>
        session.Status
            is TrainingSessionStatus.Scheduled
                or TrainingSessionStatus.InProgress
                or TrainingSessionStatus.Completed;

    private static bool IsValidVersion(string? version) =>
        !string.IsNullOrWhiteSpace(version) && version.Length <= 64;

    private static bool VersionMatches(TrainingSession session, string? expected) =>
        string.Equals(
            expected,
            Convert.ToBase64String(session.RowVersion ?? []),
            StringComparison.Ordinal
        );

    private Error Denied() =>
        Error.Forbidden("attendance.forbidden", messages["attendance.forbidden"]);

    private Error Missing() =>
        Error.NotFound("attendance.notFound", messages["attendance.notFound"]);

    private Error Conflict(string key) =>
        Error.Conflict($"attendance.{key}", messages[$"attendance.{key}"]);

    private Error Invalid(string key) =>
        Error.Validation($"attendance.{key}", messages[$"attendance.{key}"]);

    private sealed record Mark(AttendanceStatus Status, string? Reason);

    private sealed record AuthorizedSession(
        TrainingSession Session,
        IReadOnlyList<TrainingSessionCoach> Coaches,
        bool Assigned,
        bool HasBranchAccess
    );
}
