using Core.Application.Abstractions.Sports;
using Core.Application.Common;

namespace CRM.Application.Abstractions;

/// <summary>
/// Slim CRM ACL contract delegating sports taxonomy and athlete sporting profile lookups
/// to SportsCore without creating direct cross-module dependencies.
/// </summary>
public interface ICrmSportsContract
{
    /// <summary>Returns all active canonical sports.</summary>
    Task<Result<IReadOnlyList<SportDto>>> GetActiveSportsAsync(CancellationToken ct = default);

    /// <summary>Checks whether the supplied sport identifier refers to an active canonical sport.</summary>
    Task<Result<bool>> IsSportValidAsync(Guid sportId, CancellationToken ct = default);

    /// <summary>Resolves or creates a tenant-scoped athlete sporting profile for a canonical contact.</summary>
    Task<Result<AthleteProfileDto>> GetOrCreateAthleteProfileAsync(
        Guid tenantId,
        Guid canonicalContactId,
        CancellationToken ct = default
    );

    /// <summary>Lists active sport participations for an athlete profile within the specified tenant.</summary>
    Task<Result<IReadOnlyList<AthleteSportParticipationDto>>> GetAthleteParticipationsAsync(
        Guid athleteProfileId,
        Guid? tenantId,
        CancellationToken ct = default
    );
}
