using Core.Domain.Abstractions;
using Integrations.Domain.Entities;

namespace Integrations.Domain.Interfaces;

using Entity = Entities.Integration;

/// <summary>
      /// Integration repository interface
      /// </summary>
public interface IIntegrationRepository : IRepository<Entity, Guid>
      {
      /// <summary>
            /// Get paginated list of integrations with optional search
            /// </summary>
      Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default
            );

            /// <summary>
                  /// Check if a integration with the given name already exists
                  /// </summary>
            Task<bool> NameExistsAsync(string name, Guid? excludeId = null, CancellationToken ct = default);
                  }