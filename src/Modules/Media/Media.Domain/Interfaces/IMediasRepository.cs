using Core.Domain.Abstractions;
using Media.Domain.Entities;

namespace Media.Domain.Interfaces;

using Entity = Entities.Medias;

/// <summary>
      /// Medias repository interface
      /// </summary>
public interface IMediasRepository : IRepository<Entity, Guid>
      {
      /// <summary>
            /// Get paginated list of medias with optional search
            /// </summary>
      Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default
            );

            /// <summary>
                  /// Check if a medias with the given name already exists
                  /// </summary>
            Task<bool> NameExistsAsync(string name, Guid? excludeId = null, CancellationToken ct = default);
                  }