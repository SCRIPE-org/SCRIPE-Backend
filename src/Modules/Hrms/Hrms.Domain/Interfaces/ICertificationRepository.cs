using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

/// <summary>
/// Certification repository interface
/// </summary>
public interface ICertificationRepository : IRepository<Certification, Guid>
{
    /// <summary>
    /// Get paginated list of certifications with optional search
    /// </summary>
    Task<(IReadOnlyList<Certification> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          string? sortBy = null,
          string? sortDirection = null,
          CancellationToken ct = default);
}