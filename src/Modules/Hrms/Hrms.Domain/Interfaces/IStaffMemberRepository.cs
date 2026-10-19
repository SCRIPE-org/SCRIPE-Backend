using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

/// <summary>
/// StaffMember repository interface
/// </summary>
public interface IStaffMemberRepository : IRepository<StaffMember, Guid>
{
    /// <summary>
    /// Get paginated list of staffMembers with optional search
    /// </summary>
    Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          string? sortBy = null,
          string? sortDirection = null,
          CancellationToken ct = default);

    /// <summary>Lookup-specific page with the resolved tenant predicate applied before count and paging.</summary>
    Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetLookupPagedAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        IReadOnlyList<string>? emailSearchAliases = null,
        CancellationToken ct = default);
}
