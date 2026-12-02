using Core.Application.Abstractions.Crm;

namespace CRM.Infrastructure.Services;

/// <summary>
/// Safe fail-closed fallback implementation of <see cref="ICrmTenantUserLookupReader"/>
/// when running CRM infrastructure without the Identity module registered.
/// </summary>
public sealed class FallbackCrmTenantUserLookupReader : ICrmTenantUserLookupReader
{
    public Task<IReadOnlyList<CrmAssigneeCandidateDto>> SearchActiveUsersAsync(
        Guid tenantId,
        string? search,
        int limit,
        CancellationToken ct = default
    ) =>
        Task.FromResult<IReadOnlyList<CrmAssigneeCandidateDto>>(
            Array.Empty<CrmAssigneeCandidateDto>()
        );

    public Task<IReadOnlyList<CrmAssigneeCandidateDto>> SearchActiveUsersAsync(
        Guid tenantId,
        string? search,
        int limit,
        bool includeEmailInSearch,
        CancellationToken ct = default
    ) =>
        Task.FromResult<IReadOnlyList<CrmAssigneeCandidateDto>>(
            Array.Empty<CrmAssigneeCandidateDto>()
        );

    public Task<bool> IsActiveUserInTenantAsync(
        Guid tenantId,
        Guid actorId,
        CancellationToken ct = default
    ) => Task.FromResult(false);

    public Task<IReadOnlyDictionary<Guid, string>> GetUserDisplayNamesAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> actorIds,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
}
