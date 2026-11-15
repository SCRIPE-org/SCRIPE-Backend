using Academy.Application.Contracts;

namespace Academy.Application.DTOs;

public sealed record AthleteDto(
    Guid Id,
    Guid PartyId,
    Guid AthleteProfileId,
    Guid? GuardianPartyId,
    Guid? PrimaryBranchId,
    string MembershipNumber,
    string? PhoneNumber,
    string? QrCodeToken,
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

public sealed record AthleteCardDto(
    Guid AthleteId,
    string MembershipNumber,
    string FirstNameEn,
    string LastNameEn,
    string FirstNameAr,
    string LastNameAr,
    string? AcademyName,
    string? PrimaryBranchName,
    IReadOnlyList<string> Sports,
    string Status,
    DateOnly IntakeDate,
    string CardToken
);

public sealed record AthleteQrDto(
    string MembershipNumber,
    string CardToken,
    string CardUrl,
    string QrCodeDataUri
);

public sealed record AcademySetupSportDto(
    Guid SportId,
    string Code,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    bool IsEnabled,
    int ActiveProgramsCount
);

public sealed record GuardianSummaryDto(
    Guid GuardianPartyId,
    string GuardianName,
    string GuardianPhone,
    string GuardianRelationship,
    int EnrolledAthletesCount
);
