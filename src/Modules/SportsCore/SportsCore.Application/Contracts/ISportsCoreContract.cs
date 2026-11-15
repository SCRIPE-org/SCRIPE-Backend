using SportsCore.Application.DTOs;

namespace SportsCore.Application.Contracts;

/// <summary>
/// Cross-module public contract for sports taxonomy and athlete profiles.
/// Allows modules like Academy and Venue to resolve sport and discipline identities
/// and link athlete profiles without direct cross-module database foreign keys.
/// </summary>
public interface ISportsCoreContract
{
    Task<IReadOnlyList<SportDto>> GetActiveSportsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<DisciplineDto>> GetDisciplinesBySportAsync(Guid sportId, CancellationToken ct = default);
    Task<SportDto?> GetSportByIdAsync(Guid sportId, CancellationToken ct = default);
    Task<DisciplineDto?> GetDisciplineByIdAsync(Guid disciplineId, CancellationToken ct = default);
    Task<bool> IsSportValidAsync(Guid sportId, CancellationToken ct = default);
    Task<bool> IsDisciplineValidAsync(Guid sportId, Guid disciplineId, CancellationToken ct = default);

    // Sprint 2: Sovereign AthleteProfile and Multi-Sport Participations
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

    // Sprint 4: Coach Sport Suitability
    Task<IReadOnlyList<CoachSportProfileDto>> GetCoachProfilesAsync(Guid staffMemberId, CancellationToken ct = default);
    Task<IReadOnlyList<CoachSportProfileDto>> GetCoachProfilesAsync(Guid staffMemberId, Guid? tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<CoachSportProfileDto>> GetActiveCoachesBySportAsync(Guid tenantId, Guid? sportId = null, CancellationToken ct = default);
    Task<bool> IsCoachQualifiedForSportAsync(Guid tenantId, Guid staffMemberId, Guid sportId, Guid? disciplineId = null, CancellationToken ct = default);
    Task<CoachSportProfileDto> RegisterCoachProfileAsync(
        Guid tenantId,
        Guid staffMemberId,
        Guid sportId,
        Guid? disciplineId,
        string? qualificationLevel,
        string? licenseNumber,
        DateOnly? licenseExpiryDate,
        CancellationToken ct = default);
}
