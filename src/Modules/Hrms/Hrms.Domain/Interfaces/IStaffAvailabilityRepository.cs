using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

/// <summary>
/// StaffAvailability repository interface
/// </summary>
public interface IStaffAvailabilityRepository : IRepository<StaffAvailability, Guid>
{
    /// <summary>
    /// Get paginated list of staffAvailabilities with optional search
    /// </summary>
    Task<(IReadOnlyList<StaffAvailability> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          string? sortBy = null,
          string? sortDirection = null,
          CancellationToken ct = default);
}