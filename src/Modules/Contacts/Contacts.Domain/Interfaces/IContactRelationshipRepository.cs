using Contacts.Domain.Entities;
using Core.Domain.Abstractions;

namespace Contacts.Domain.Interfaces;

/// <summary>
/// ContactRelationship repository interface
/// </summary>
public interface IContactRelationshipRepository : IRepository<ContactRelationship, Guid>
{
    /// <summary>
    /// Get paginated list of contactRelationships with optional search
    /// </summary>
    Task<(IReadOnlyList<ContactRelationship> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<ContactRelationship> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        int page,
        int pageSize,
        string? search,
        Guid? contactId,
        CancellationToken ct = default
    ) => GetPagedAsync(tenantId, page, pageSize, search, ct);
}
