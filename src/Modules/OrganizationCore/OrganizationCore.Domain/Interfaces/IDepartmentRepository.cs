using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Interfaces;

/// <summary>
      /// Department repository interface
      /// </summary>
public interface IDepartmentRepository : IRepository<Department, Guid>
      {
      /// <summary>
            /// Get paginated list of departments with optional search
            /// </summary>
      Task<(IReadOnlyList<Department> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default);
            }