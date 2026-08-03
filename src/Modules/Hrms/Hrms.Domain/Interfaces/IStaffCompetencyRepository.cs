using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

/// <summary>
/// StaffCompetency repository interface
/// </summary>
public interface IStaffCompetencyRepository : IRepository<StaffCompetency, Guid>
{
    /// <summary>
    /// Get paginated list of staffCompetencies with optional search
    /// </summary>
    Task<(IReadOnlyList<StaffCompetency> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          string? sortBy = null,
          string? sortDirection = null,
          CancellationToken ct = default);
}