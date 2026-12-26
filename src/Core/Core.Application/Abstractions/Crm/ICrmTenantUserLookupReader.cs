namespace Core.Application.Abstractions.Crm;

/// <summary>
/// Cross-module tenant-scoped reader for active CRM assignee operational users and customer accounts and their display names.
/// Never leaks platform-level admins (<c>TenantId == null</c>) or cross-tenant accounts.
/// </summary>
public interface ICrmTenantUserLookupReader
{
    /// <summary>
    /// Searches active, non-deleted operational users and customer accounts belonging strictly to <paramref name="tenantId"/>.
    /// </summary>
    Task<IReadOnlyList<CrmAssigneeCandidateDto>> SearchActiveUsersAsync(
        Guid tenantId,
        string? search,
        int limit,
        CancellationToken ct = default
    );

    /// <summary>
    /// Searches active, non-deleted operational users and customer accounts belonging strictly to <paramref name="tenantId"/>,
    /// optionally excluding email from search predicates when caller FLS masks <c>email</c>.
    /// </summary>
    Task<IReadOnlyList<CrmAssigneeCandidateDto>> SearchActiveUsersAsync(
        Guid tenantId,
        string? search,
        int limit,
        bool includeEmailInSearch,
        CancellationToken ct = default
    ) => SearchActiveUsersAsync(tenantId, search, limit, ct);

    /// <summary>
    /// Verifies that <paramref name="actorId"/> corresponds to an active, non-deleted operational user or customer account
    /// strictly belonging to <paramref name="tenantId"/>.
    /// </summary>
    Task<bool> IsActiveUserInTenantAsync(
        Guid tenantId,
        Guid actorId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Batch-resolves human-readable display names for a collection of actor IDs strictly scoped to <paramref name="tenantId"/>.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> GetUserDisplayNamesAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> actorIds,
        CancellationToken ct = default
    );
}
