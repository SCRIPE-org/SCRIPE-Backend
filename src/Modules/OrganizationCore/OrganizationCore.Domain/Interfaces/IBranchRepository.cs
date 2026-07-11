using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Interfaces;

/// <summary>
      /// Branch repository interface
      /// </summary>
public interface IBranchRepository : IRepository<Branch, Guid>
      {
      /// <summary>
            /// Get paginated list of branches with optional search
            /// </summary>
      Task<(IReadOnlyList<Branch> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default);
            }