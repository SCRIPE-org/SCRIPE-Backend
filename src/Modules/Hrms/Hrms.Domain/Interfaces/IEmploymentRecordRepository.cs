using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Interfaces;

/// <summary>
/// EmploymentRecord repository interface
/// </summary>
public interface IEmploymentRecordRepository : IRepository<EmploymentRecord, Guid>
{
    /// <summary>
    /// Get paginated list of employmentRecords with optional search
    /// </summary>
    Task<(IReadOnlyList<EmploymentRecord> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          string? sortBy = null,
          string? sortDirection = null,
          CancellationToken ct = default);
}