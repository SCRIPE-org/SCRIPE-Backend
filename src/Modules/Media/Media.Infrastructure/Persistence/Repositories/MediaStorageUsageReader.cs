using System.Text.Json;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Media.Application.Abstractions;
using Media.Application.Commands;
using Microsoft.EntityFrameworkCore;

namespace Media.Infrastructure.Persistence.Repositories;

/// <summary>
/// Computes active tenant storage consumption from persisted media files and in-flight upload staging.
/// </summary>
public sealed class MediaStorageUsageReader(
    MediaDbContext context,
    IRlsElevationScope? rlsElevation = null
) : IMediaStorageUsageReader
{
    public async Task<long> GetUsedStorageBytesAsync(Guid tenantId, CancellationToken ct = default)
    {
        using var rlsScope =
            rlsElevation?.Begin(
                RlsElevationReason.IdentityResolution,
                "MediaStorageUsageReader.GetUsedStorageBytes"
            )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.IdentityResolution,
                "MediaStorageUsageReader.GetUsedStorageBytes"
            );

        var persistedBytes = await context
            .MediaFiles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(file => file.TenantId == tenantId && !file.IsDeleted)
            .SumAsync(file => (long?)file.Size, ct)
            ?? 0L;

        return persistedBytes + GetActiveStagingBytes(tenantId);
    }

    private static long GetActiveStagingBytes(Guid tenantId)
    {
        var tempRoot = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "temp");
        if (!Directory.Exists(tempRoot))
        {
            return 0L;
        }

        long stagingBytes = 0L;
        try
        {
            foreach (var sessionDir in Directory.EnumerateDirectories(tempRoot))
            {
                try
                {
                    var metadataPath = Path.Combine(sessionDir, "metadata.json");
                    if (!File.Exists(metadataPath))
                    {
                        continue;
                    }

                    var metadata = JsonSerializer.Deserialize<UploadSessionMetadata>(
                        File.ReadAllText(metadataPath)
                    );
                    if (metadata is null || metadata.TenantId != tenantId)
                    {
                        continue;
                    }

                    foreach (var chunkFile in Directory.EnumerateFiles(sessionDir, "chunk_*"))
                    {
                        stagingBytes += new FileInfo(chunkFile).Length;
                    }
                }
                catch
                {
                    // Concurrent session completion or cleanup may delete staging files mid-scan.
                }
            }
        }
        catch
        {
            return stagingBytes;
        }

        return stagingBytes;
    }
}
