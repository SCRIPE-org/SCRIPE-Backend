using Core.Application.Common;

namespace Core.Application.Abstractions.Sports;

/// <summary>
/// Canonical cross-module contract for sports taxonomy, athlete sporting profiles,
/// and coach sport qualifications owned by the SportsCore Shared Kernel.
/// </summary>
public interface ISportsCoreContract
{
    /// <summary>Returns all active, non-deleted canonical sports.</summary>
    Task<Result<IReadOnlyList<SportDto>>> GetActiveSportsAsync(CancellationToken ct = default);

    /// <summary>Returns all active, non-deleted disciplines belonging to a sport.</summary>
    Task<Result<IReadOnlyList<DisciplineDto>>> GetDisciplinesBySportAsync(
        Guid sportId,
        CancellationToken ct = default
    );

    /// <summary>Retrieves a non-deleted canonical sport by its identifier.</summary>
    Task<Result<SportDto?>> GetSportByIdAsync(Guid sportId, CancellationToken ct = default);

    /// <summary>Retrieves a non-deleted canonical discipline by its identifier.</summary>
    Task<Result<DisciplineDto?>> GetDisciplineByIdAsync(
        Guid disciplineId,
        CancellationToken ct = default
    );

    /// <summary>Validates that a sport exists, is not deleted, and is active.</summary>
    Task<Result<bool>> IsSportValidAsync(Guid sportId, CancellationToken ct = default);

    /// <summary>Validates that a discipline exists under the specified sport, is not deleted, and is active.</summary>
    Task<Result<bool>> IsDisciplineValidAsync(
        Guid sportId,
        Guid disciplineId,
        CancellationToken ct = default
    );

    /// <summary>Resolves or creates a tenant-scoped athlete sporting profile for a canonical contact.</summary>
    Task<Result<AthleteProfileDto>> GetOrCreateAthleteProfileAsync(
        Guid tenantId,
        Guid contactId,
        CancellationToken ct = default
    );

    /// <summary>Adds or reactivates a sport participation for a tenant-owned athlete profile.</summary>
    Task<Result<AthleteSportParticipationDto>> AddSportParticipationAsync(
        Guid tenantId,
        Guid athleteProfileId,
        Guid sportId,
        Guid? disciplineId,
        string skillLevel,
        DateOnly joinedDate,
        CancellationToken ct = default
    );

    /// <summary>Lists active sport participations for an athlete profile in the current tenant.</summary>
    Task<Result<IReadOnlyList<AthleteSportParticipationDto>>> GetAthleteParticipationsAsync(
        Guid athleteProfileId,
        CancellationToken ct = default
    );

    /// <summary>Lists active sport participations for an athlete profile in the specified authorized tenant.</summary>
    Task<Result<IReadOnlyList<AthleteSportParticipationDto>>> GetAthleteParticipationsAsync(
        Guid athleteProfileId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Deactivates an active sport participation for a tenant-owned athlete profile.</summary>
    Task<Result<bool>> EndSportParticipationAsync(
        Guid tenantId,
        Guid athleteProfileId,
        Guid sportId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns non-PII active sport and discipline names for public athlete card projection.
    /// Callers must first validate the active athlete, active tenant, and <c>Academy.Enabled</c> feature gate.
    /// </summary>
    Task<Result<IReadOnlyList<PublicAthleteSportDto>>> GetPublicAthleteSportsAsync(
        Guid tenantId,
        Guid athleteProfileId,
        CancellationToken ct = default
    );

    /// <summary>Lists active coach sport qualification profiles for a staff member in the current tenant.</summary>
    Task<Result<IReadOnlyList<CoachSportProfileDto>>> GetCoachProfilesAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    );

    /// <summary>Lists active coach sport qualification profiles for a staff member in the specified authorized tenant.</summary>
    Task<Result<IReadOnlyList<CoachSportProfileDto>>> GetCoachProfilesAsync(
        Guid staffMemberId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Lists active, non-expired coach sport qualification profiles for a tenant and optional sport filter.</summary>
    Task<Result<IReadOnlyList<CoachSportProfileDto>>> GetActiveCoachesBySportAsync(
        Guid tenantId,
        Guid? sportId = null,
        CancellationToken ct = default
    );

    /// <summary>Checks whether a coach holds an active, non-expired qualification for the given sport/discipline.</summary>
    Task<Result<bool>> IsCoachQualifiedForSportAsync(
        Guid tenantId,
        Guid staffMemberId,
        Guid sportId,
        Guid? disciplineId = null,
        CancellationToken ct = default
    );

    /// <summary>Registers a new coach sport qualification profile after verifying sport/discipline and duplicate constraints.</summary>
    Task<Result<CoachSportProfileDto>> RegisterCoachProfileAsync(
        Guid tenantId,
        Guid staffMemberId,
        Guid sportId,
        Guid? disciplineId,
        string? qualificationLevel,
        string? licenseNumber,
        DateOnly? licenseExpiryDate,
        CancellationToken ct = default
    );
}
