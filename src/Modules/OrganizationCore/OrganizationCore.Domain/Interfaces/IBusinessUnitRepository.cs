using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Interfaces;

/// <summary>
      /// BusinessUnit repository interface
      /// </summary>
public interface IBusinessUnitRepository : IRepository<BusinessUnit, Guid>
      {
      /// <summary>
            /// Get paginated list of businessUnits with optional search
            /// </summary>
      Task<(IReadOnlyList<BusinessUnit> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default);
            }