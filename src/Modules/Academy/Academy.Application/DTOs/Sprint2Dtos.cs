using SportsCore.Application.DTOs;

namespace Academy.Application.DTOs;

public sealed record AthleteDto(
    Guid Id,
    Guid PartyId,
    Guid AthleteProfileId,
    Guid? GuardianPartyId,
    Guid? PrimaryBranchId,
    string FirstNameEn,
    string LastNameEn,
    string FirstNameAr,
    string LastNameAr,
    DateOnly DateOfBirth,
    string Gender,
    bool IsMinor,
    string? NationalId,
    string? GuardianName,
    string? GuardianPhone,
    string? GuardianRelationship,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    bool MedicalClearanceSigned,
    string? MedicalNotes,
    bool GuardianConsentSigned,
    DateOnly IntakeDate,
    string Status,
    IReadOnlyList<AthleteSportParticipationDto> Participations
);

public sealed record GuardianSummaryDto(
    Guid GuardianPartyId,
    string GuardianName,
    string GuardianPhone,
    string GuardianRelationship,
    int EnrolledAthletesCount
);
