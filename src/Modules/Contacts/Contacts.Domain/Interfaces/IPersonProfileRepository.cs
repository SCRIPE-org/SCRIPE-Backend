using Contacts.Domain.Entities;
using Core.Domain.Abstractions;

namespace Contacts.Domain.Interfaces;

/// <summary>
/// PersonProfile repository interface
/// </summary>
public interface IPersonProfileRepository : IRepository<PersonProfile, Guid>
{
    Task<PersonProfile?> GetByContactIdAsync(Guid contactId, CancellationToken ct = default);

    /// <summary>Returns the active profile tracked for a canonical identity update.</summary>
    Task<PersonProfile?> GetByContactIdForUpdateAsync(
        Guid contactId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get paginated list of personProfiles with optional search
    /// </summary>
    Task<(IReadOnlyList<PersonProfile> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<PersonProfile> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        Guid? contactId,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, ct);

    /// <summary>
    /// Whether a PersonProfile row exists for this tenant and ContactId, optionally excluding one
    /// row for Update. Includes soft-deleted rows because the database's unique ContactId index
    /// also reserves them until purge.
    /// </summary>
    Task<bool> ContactIdExistsAsync(
        Guid contactId,
        Guid tenantId,
        Guid? excludeId = null,
        CancellationToken ct = default
    );
}
