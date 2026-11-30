using Academy.Application.DTOs;
using Academy.Domain.Entities;

namespace Academy.Application.Abstractions;

public interface ISessionAttendanceStore
{
    Task<IReadOnlyList<AttendanceRow>> RegisterAsync(TrainingSession session, CancellationToken ct);
    Task<bool> CanRecordAllAsync(TrainingSession session, Guid[] athleteIds, CancellationToken ct);
    Task<SessionAttendance?> FindAsync(
        Guid tenant,
        Guid sessionId,
        Guid athleteId,
        bool track,
        CancellationToken ct
    );
    Task<IReadOnlyList<AttendanceHistoryEntry>> HistoryAsync(
        Guid tenant,
        Guid sessionId,
        Guid athleteId,
        CancellationToken ct
    );
    Task<bool> SaveBulkAsync(
        TrainingSession session,
        IReadOnlyList<SessionAttendance> entries,
        CancellationToken ct
    );
    Task<bool> SaveCorrectionAsync(
        TrainingSession session,
        AttendanceCorrection correction,
        CancellationToken ct
    );
}

public static class AttendanceProjection
{
    public static AttendanceRecord ToDto(this SessionAttendance entry) =>
        new(
            entry.AthleteId,
            entry.Status.ToString(),
            entry.Reason,
            entry.RecordedBy,
            DateTime.SpecifyKind(entry.RecordedAtUtc, DateTimeKind.Utc),
            entry.RowVersion.ToString("D")
        );
}
