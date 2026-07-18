namespace Media.Application.Abstractions;

/// <summary>
/// Reads committed tenant storage usage without exposing persistence concerns to upload handlers.
/// </summary>
public interface IMediaStorageUsageReader
{
    Task<long> GetUsedStorageBytesAsync(Guid tenantId, CancellationToken ct = default);
}
