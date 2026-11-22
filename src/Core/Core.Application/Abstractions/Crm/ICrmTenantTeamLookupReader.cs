namespace Core.Application.Abstractions.Crm;

/// <summary>
/// Cross-module tenant-scoped reader for active organizational teams eligible for CRM assignment.
/// </summary>
public interface ICrmTenantTeamLookupReader
{
    /// <summary>
    /// Searches active, non-deleted organizational teams belonging strictly to <paramref name="tenantId"/>.
    /// </summary>
    Task<IReadOnlyList<CrmAssigneeCandidateDto>> SearchActiveTeamsAsync(
        Guid tenantId,
        string? search,
        int limit,
        CancellationToken ct = default
    );

    /// <summary>
    /// Verifies that <paramref name="teamId"/> corresponds to an active, non-deleted team strictly belonging to <paramref name="tenantId"/>.
    /// </summary>
    Task<bool> IsActiveTeamInTenantAsync(
        Guid tenantId,
        Guid teamId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Batch-resolves human-readable display names for organizational teams strictly scoped to <paramref name="tenantId"/>.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> GetTeamDisplayNamesAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> teamIds,
        CancellationToken ct = default
    );
}
