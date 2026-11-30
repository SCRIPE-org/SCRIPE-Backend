namespace Academy.Application.DTOs;

public sealed record AttendanceEntry(Guid AthleteId, string? Status, string? Reason);

public sealed record BulkAttendanceRequest(
    string? ExpectedSessionVersion,
    IReadOnlyList<AttendanceEntry?>? Entries
);

public sealed record CorrectAttendanceRequest(
    string? ExpectedVersion,
    string? ExpectedSessionVersion,
    string? Status,
    string? Reason,
    string? CorrectionReason
);

public sealed record AttendanceRecord(
    Guid AthleteId,
    string Status,
    string? Reason,
    Guid RecordedBy,
    DateTime RecordedAtUtc,
    string Version
);

public sealed record BulkAttendanceResponse(IReadOnlyList<AttendanceRecord> Records);

public sealed record AttendanceRow(
    Guid AthleteId,
    string DisplayNameEn,
    string DisplayNameAr,
    bool IsEligible,
    AttendanceRecord? Attendance
);

public sealed record AttendanceRegister(
    TrainingSessionDto Session,
    bool CanRecord,
    bool CanCorrect,
    IReadOnlyList<AttendanceRow> Rows
);

public sealed record AttendanceHistoryEntry(
    Guid ActorId,
    DateTime ChangedAtUtc,
    string CorrectionReason,
    AttendanceRecord Before,
    AttendanceRecord After
);
