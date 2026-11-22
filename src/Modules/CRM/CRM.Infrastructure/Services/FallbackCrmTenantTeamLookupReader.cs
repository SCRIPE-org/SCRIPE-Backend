using Core.Application.Abstractions.Crm;

namespace CRM.Infrastructure.Services;

/// <summary>
/// Safe fail-closed fallback implementation of <see cref="ICrmTenantTeamLookupReader"/>
/// when running CRM infrastructure without the OrganizationCore module registered.
/// </summary>
public sealed class FallbackCrmTenantTeamLookupReader : ICrmTenantTeamLookupReader
{
    public Task<IReadOnlyList<CrmAssigneeCandidateDto>> SearchActiveTeamsAsync(
        Guid tenantId,
        string? search,
        int limit,
        CancellationToken ct = default
    ) =>
        Task.FromResult<IReadOnlyList<CrmAssigneeCandidateDto>>(
            Array.Empty<CrmAssigneeCandidateDto>()
        );

    public Task<bool> IsActiveTeamInTenantAsync(
        Guid tenantId,
        Guid teamId,
        CancellationToken ct = default
    ) => Task.FromResult(false);

    public Task<IReadOnlyDictionary<Guid, string>> GetTeamDisplayNamesAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> teamIds,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
}
