using AstraFlow.Security;
using Core.Application.Abstractions.Sports;

namespace Academy.Application.DTOs;

public sealed record AthleteDto(
    Guid Id,
    Guid ContactId,
    Guid AthleteProfileId,
    Guid? GuardianContactId,
    Guid? PrimaryBranchId,
    string MembershipNumber,
    [property: AstraSensitive] string? PhoneNumber,
    string FirstNameEn,
    string LastNameEn,
    string FirstNameAr,
    string LastNameAr,
    DateOnly DateOfBirth,
    string Gender,
    bool IsMinor,
    [property: AstraSensitive] string? NationalId,
    string? GuardianName,
    [property: AstraSensitive] string? GuardianPhone,
    string? GuardianRelationship,
    string? EmergencyContactName,
    [property: AstraSensitive] string? EmergencyContactPhone,
    bool MedicalClearanceSigned,
    [property: AstraSensitive] string? MedicalNotes,
    bool GuardianConsentSigned,
    DateOnly IntakeDate,
    string Status,
    IReadOnlyList<AthleteSportParticipationDto> Participations
);

public sealed record AthleteCardSportDto(
    string SportNameEn,
    string SportNameAr,
    string? DisciplineNameEn,
    string? DisciplineNameAr
);

public sealed record AthleteCardDto(
    string MembershipNumber,
    string FirstNameEn,
    string LastNameEn,
    string FirstNameAr,
    string LastNameAr,
    string? AcademyNameEn,
    string? AcademyNameAr,
    string? PrimaryBranchNameEn,
    string? PrimaryBranchNameAr,
    IReadOnlyList<AthleteCardSportDto> Sports,
    string Status,
    DateOnly IntakeDate,
    [property: AstraRedact] string CardToken,
    [property: AstraRedact] string? QrCodeDataUri = null
);

public sealed record AthleteQrDto(
    string MembershipNumber,
    [property: AstraRedact] string CardToken,
    string CardUrl,
    [property: AstraRedact] string QrCodeDataUri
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
    Guid GuardianContactId,
    string GuardianName,
    [property: AstraSensitive] string GuardianPhone,
    string GuardianRelationship,
    int EnrolledAthletesCount
);
