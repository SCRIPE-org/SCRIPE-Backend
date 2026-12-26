using Contacts.Domain.Entities;
using Core.Domain.Abstractions;

namespace Contacts.Domain.Interfaces;

/// <summary>
/// ContactRole repository interface
/// </summary>
public interface IContactRoleRepository : IRepository<ContactRole, Guid>
{
    /// <summary>
    /// Get paginated list of contactRoles with optional search
    /// </summary>
    Task<(IReadOnlyList<ContactRole> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<ContactRole> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        Guid? contactId,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, ct);
}
