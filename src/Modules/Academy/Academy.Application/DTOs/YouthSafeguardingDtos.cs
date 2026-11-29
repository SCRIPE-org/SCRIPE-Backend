namespace Academy.Application.DTOs;

/// <summary>
/// Domain-level record representing an athlete minor record with classified sensitive fields.
/// </summary>
public sealed record YouthAthleteRecord(
    Guid AthleteId,
    string FullName,
    DateOnly DateOfBirth,
    string? JerseyNumber,
    string? AttendanceStatus,
    string? NationalId,
    string? MedicalNotes,
    string? GuardianName,
    string? GuardianPhone,
    string? EmergencyContactName = null,
    string? EmergencyContactPhone = null
);

/// <summary>
/// Sanitized projection where unauthorized sensitive fields have been stripped fail-closed.
/// </summary>
public sealed record SanitizedYouthAthleteView(
    Guid AthleteId,
    string FullName,
    DateOnly DateOfBirth,
    string? JerseyNumber,
    string? AttendanceStatus,
    string? NationalId,
    string? MedicalNotes,
    string? GuardianName,
    string? GuardianPhone,
    string? EmergencyContactName = null,
    string? EmergencyContactPhone = null
);
