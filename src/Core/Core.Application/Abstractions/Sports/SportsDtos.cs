using AstraFlow.Security;

namespace Core.Application.Abstractions.Sports;

/// <summary>
/// Canonical sport taxonomy classification owned by the SportsCore Shared Kernel.
/// </summary>
public sealed record SportDto(
    Guid Id,
    string Code,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    bool IsActive
);

/// <summary>
/// Canonical sport discipline classification within a sport.
/// </summary>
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

/// <summary>
/// Sovereign athlete sporting profile linked to a Contacts contact.
/// </summary>
public sealed record AthleteProfileDto(
    Guid Id,
    Guid ContactId,
    Guid? TenantId,
    bool IsActive,
    IReadOnlyList<AthleteSportParticipationDto> Participations
);

/// <summary>
/// Active or historical sport participation record for an athlete profile.
/// </summary>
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

/// <summary>
/// Non-PII public sport and discipline display names for anonymous athlete card verification.
/// </summary>
public sealed record PublicAthleteSportDto(
    string SportNameEn,
    string SportNameAr,
    string? DisciplineNameEn,
    string? DisciplineNameAr
);

/// <summary>
/// Coach sport qualification and license summary owned by SportsCore.
/// </summary>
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
    [property: AstraSensitive] string? LicenseNumber,
    DateOnly? LicenseExpiryDate,
    bool IsActive
);
