using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using CRM.Application.Contracts;

namespace CRM.Infrastructure.Services;

/// <summary>
/// CRM Infrastructure adapter delegating <see cref="ICrmSportsContract"/> calls
/// to the canonical <see cref="ISportsCoreContract"/> Shared Kernel contract.
/// </summary>
public sealed class CrmSportsContract(ISportsCoreContract sportsCoreContract) : ICrmSportsContract
{
    public Task<Result<IReadOnlyList<SportDto>>> GetActiveSportsAsync(
        CancellationToken ct = default
    ) => sportsCoreContract.GetActiveSportsAsync(ct);

    public Task<Result<bool>> IsSportValidAsync(
        Guid sportId,
        CancellationToken ct = default
    ) => sportsCoreContract.IsSportValidAsync(sportId, ct);

    public Task<Result<AthleteProfileDto>> GetOrCreateAthleteProfileAsync(
        Guid tenantId,
        Guid partyId,
        CancellationToken ct = default
    ) => sportsCoreContract.GetOrCreateAthleteProfileAsync(tenantId, partyId, ct);

    public Task<Result<IReadOnlyList<AthleteSportParticipationDto>>> GetAthleteParticipationsAsync(
        Guid athleteProfileId,
        Guid? tenantId,
        CancellationToken ct = default
    ) => sportsCoreContract.GetAthleteParticipationsAsync(athleteProfileId, tenantId, ct);
}
