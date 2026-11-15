namespace Academy.Application.Contracts;

/// <summary>
/// Academy consumer-owned port for sports taxonomy, athlete profiles, and coach suitability.
/// Decouples Academy.Application from direct project dependency on SportsCore.Application.
/// Implemented by an adapter in Academy.Infrastructure.
/// </summary>
public interface IAcademySportsContract
{
    Task<IReadOnlyList<SportDto>> GetActiveSportsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<DisciplineDto>> GetDisciplinesBySportAsync(Guid sportId, CancellationToken ct = default);
    Task<SportDto?> GetSportByIdAsync(Guid sportId, CancellationToken ct = default);
    Task<DisciplineDto?> GetDisciplineByIdAsync(Guid disciplineId, CancellationToken ct = default);
    Task<bool> IsSportValidAsync(Guid sportId, CancellationToken ct = default);
    Task<bool> IsDisciplineValidAsync(Guid sportId, Guid disciplineId, CancellationToken ct = default);

    // Sovereign AthleteProfile and Multi-Sport Participations
    Task<AthleteProfileDto> GetOrCreateAthleteProfileAsync(Guid tenantId, Guid partyId, CancellationToken ct = default);
    Task<AthleteSportParticipationDto> AddSportParticipationAsync(
        Guid tenantId,
        Guid athleteProfileId,
        Guid sportId,
        Guid? disciplineId,
        string skillLevel,
        DateOnly joinedDate,
        CancellationToken ct = default);
    Task<IReadOnlyList<AthleteSportParticipationDto>> GetAthleteParticipationsAsync(Guid athleteProfileId, CancellationToken ct = default);
    Task<IReadOnlyList<AthleteSportParticipationDto>> GetAthleteParticipationsAsync(Guid athleteProfileId, Guid? tenantId, CancellationToken ct = default);
    Task<bool> EndSportParticipationAsync(Guid tenantId, Guid athleteProfileId, Guid sportId, CancellationToken ct = default);

    // Coach Sport Suitability
    Task<IReadOnlyList<CoachSportProfileDto>> GetCoachProfilesAsync(Guid staffMemberId, CancellationToken ct = default);
    Task<IReadOnlyList<CoachSportProfileDto>> GetCoachProfilesAsync(Guid staffMemberId, Guid? tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<CoachSportProfileDto>> GetActiveCoachesBySportAsync(Guid tenantId, Guid? sportId = null, CancellationToken ct = default);
    Task<bool> IsCoachQualifiedForSportAsync(Guid tenantId, Guid staffMemberId, Guid sportId, Guid? disciplineId = null, CancellationToken ct = default);
}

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
