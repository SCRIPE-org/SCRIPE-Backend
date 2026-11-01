namespace SportsCore.Application.DTOs;

public sealed record SportDto(
    Guid Id,
    string Code,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    bool IsActive
);

public sealed record DisciplineDto(
    Guid Id,
    Guid SportId,
    string Code,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    bool IsActive
);

public sealed record AthleteProfileDto(
    Guid Id,
    Guid PartyId,
    Guid? TenantId,
    bool IsActive,
    IReadOnlyList<AthleteSportParticipationDto> Participations
);

public sealed record AthleteSportParticipationDto(
    Guid Id,
    Guid AthleteProfileId,
    Guid SportId,
    string SportNameEn,
    string SportNameAr,
    Guid? DisciplineId,
    string? DisciplineNameEn,
    string? DisciplineNameAr,
    string SkillLevel,
    DateOnly JoinedDate,
    bool IsActive
);

public sealed record CoachSportProfileDto(
    Guid Id,
    Guid StaffMemberId,
    Guid? TenantId,
    Guid SportId,
    string SportNameEn,
    string SportNameAr,
    Guid? DisciplineId,
    string? DisciplineNameEn,
    string? DisciplineNameAr,
    string? QualificationLevel,
    string? LicenseNumber,
    DateOnly? LicenseExpiryDate,
    bool IsActive
);
