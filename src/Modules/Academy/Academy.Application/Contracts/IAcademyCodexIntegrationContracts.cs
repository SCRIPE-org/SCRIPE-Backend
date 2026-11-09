using Core.Application.Common;

namespace Academy.Application.Contracts;

/// <summary>
/// Frozen integration contract specification for Codex S5 (Training Sessions).
/// Agent #2/3 does not implement or guess Codex domain entities; this contract defines
/// the exact read adapter boundary to be connected during the dedicated integration phase.
/// </summary>
public interface IAcademyCodexSessionContract
{
    /// <summary>
    /// Gets scheduled sessions for an offering within a date boundary.
    /// </summary>
    Task<Result<IReadOnlyList<CodexTrainingSessionSummaryDto>>> GetSessionsByOfferingAsync(
        Guid tenantId,
        Guid offeringId,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct = default);

    /// <summary>
    /// Computes coach session workload hours across assigned groups and sessions.
    /// </summary>
    Task<Result<CodexCoachWorkloadSummaryDto>> GetCoachWorkloadAsync(
        Guid tenantId,
        Guid coachStaffId,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct = default);
}

public sealed record CodexTrainingSessionSummaryDto(
    Guid SessionId,
    Guid OfferingId,
    Guid GroupId,
    Guid? LocationId,
    DateTime StartTimeUtc,
    DateTime EndTimeUtc,
    string Status,
    int ScheduledAthleteCount,
    Guid PrimaryCoachStaffId);

public sealed record CodexCoachWorkloadSummaryDto(
    Guid CoachStaffId,
    int TotalSessionsScheduled,
    int TotalSessionsCompleted,
    decimal TotalWorkloadHours,
    DateTime FromUtc,
    DateTime ToUtc);

/// <summary>
/// Frozen integration contract specification for Codex S6 (Session Attendance).
/// Agent #2/3 does not implement or guess Codex attendance tables; this contract defines
/// the exact read adapter boundary to be connected during the dedicated integration phase.
/// </summary>
public interface IAcademyCodexAttendanceContract
{
    /// <summary>
    /// Gets attendance aggregates by group within a date boundary.
    /// Denominator: recorded session athlete entries; Numerator: present athlete entries.
    /// </summary>
    Task<Result<CodexAttendanceRateSummaryDto>> GetAttendanceRatesByGroupAsync(
        Guid tenantId,
        Guid groupId,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct = default);
}

public sealed record CodexAttendanceRateSummaryDto(
    Guid GroupId,
    int TotalExpectedEntries,
    int PresentEntries,
    int AbsentEntries,
    int ExcusedEntries,
    decimal AttendanceRatePercent,
    DateTime FromUtc,
    DateTime ToUtc);
