using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

/// <summary>
/// Qualification repository interface
/// </summary>
public interface IQualificationRepository : IRepository<Qualification, Guid>
{
    /// <summary>
    /// Get paginated list of qualifications with optional search
    /// </summary>
    Task<(IReadOnlyList<Qualification> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          string? sortBy = null,
          string? sortDirection = null,
          CancellationToken ct = default);
}