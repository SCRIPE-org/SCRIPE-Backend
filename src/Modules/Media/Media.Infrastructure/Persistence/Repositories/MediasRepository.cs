using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Media.Domain.Interfaces;
using Media.Domain.Specifications;
using Media.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Media.Infrastructure.Persistence.Repositories;

using Entity = Media.Domain.Entities.Medias;

/// <summary>
      /// Medias repository implementation
      /// </summary>
public class MediasRepository : Repository<Entity, Guid>, IMediasRepository
      {
      public MediasRepository(MediaDbContext context)
      : base(context) { }

      public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
            int page,
            int pageSize,
            string? search = null,
            CancellationToken ct = default)
            {
            var query = AsNoTracking().Where(new NotDeletedSpec<Entity>());

                  if (!string.IsNullOrEmpty(search))
                  {
                  query = query.Where(new MediasSearchSpec(search));
                  }

                  var totalCount = await query.CountAsync(ct);

                  var items = await query
                  .OrderByDescending(e => e.CreatedAt)
                  .Skip((page - 1) * pageSize)
                  .Take(pageSize)
                  .ToListAsync(ct);

                  return (items, totalCount);
                  }

                  public async Task<bool> NameExistsAsync(
                        string name,
                        Guid? excludeId = null,
                        CancellationToken ct = default)
                        {
                        return await AsNoTracking()
                        .AnyAsync(
                        e => e.Name == name && (!excludeId.HasValue || e.Id != excludeId.Value),
                        ct
                        );
                        }
                        }