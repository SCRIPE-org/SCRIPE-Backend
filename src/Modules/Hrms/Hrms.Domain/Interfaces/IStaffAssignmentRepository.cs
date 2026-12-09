using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

/// <summary>
/// StaffAssignment repository interface
/// </summary>
public interface IStaffAssignmentRepository : IRepository<StaffAssignment, Guid>
{
    /// <summary>
    /// Get paginated list of staffAssignments with optional search
    /// </summary>
    Task<(IReadOnlyList<StaffAssignment> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        string? sortBy = null,
        string? sortDirection = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Lists all active (non-deleted) staff assignments matching optional search and sort criteria
    /// so application-layer operational branch filtering can preserve accurate totals across
    /// both encrypted and legacy plaintext <see cref="StaffAssignment.StaffMemberId"/> formats.
    /// </summary>
    Task<IReadOnlyList<StaffAssignment>> GetOrderedAsync(
        string? search = null,
        string? sortBy = null,
        string? sortDirection = null,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<StaffAssignment>>(Array.Empty<StaffAssignment>());
}
