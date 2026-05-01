using Core.Domain.Abstractions;
using Compliance.Domain.Entities;

namespace Compliance.Domain.Interfaces;

using Entity = Entities.Compliances;

/// <summary>
      /// Compliances repository interface
      /// </summary>
public interface ICompliancesRepository : IRepository<Entity, Guid>
      {
      /// <summary>
            /// Get paginated list of compliances with optional search
            /// </summary>
      Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default
            );

            /// <summary>
                  /// Check if a compliances with the given name already exists
                  /// </summary>
            Task<bool> NameExistsAsync(string name, Guid? excludeId = null, CancellationToken ct = default);
                  }