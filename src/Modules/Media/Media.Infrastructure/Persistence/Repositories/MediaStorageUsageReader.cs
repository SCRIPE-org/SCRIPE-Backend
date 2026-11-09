using Media.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Media.Infrastructure.Persistence.Repositories;

/// <summary>
/// Represents the MediaStorageUsageReader type.
/// </summary>
public sealed class MediaStorageUsageReader(MediaDbContext context) : IMediaStorageUsageReader
{
    public async Task<long> GetUsedStorageBytesAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await context
                .MediaFiles.AsNoTracking()
                .Where(file => file.TenantId == tenantId && !file.IsDeleted)
                .SumAsync(file => (long?)file.Size, ct)
            ?? 0L;
    }
}
