using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Interfaces;

/// <summary>
      /// Site repository interface
      /// </summary>
public interface ISiteRepository : IRepository<Site, Guid>
      {
      /// <summary>
            /// Get paginated list of sites with optional search
            /// </summary>
      Task<(IReadOnlyList<Site> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default);
            }