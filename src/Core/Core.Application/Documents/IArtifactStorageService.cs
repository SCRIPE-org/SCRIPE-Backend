namespace Core.Application.Documents;

/// <summary>
/// Categorized artifact blob storage abstraction layered over <c>IBlobStorage</c>
/// with prefix-scoped expiry pruning for staging, export, report, DSR, and rejected workbooks.
/// </summary>
public interface IArtifactStorageService
{
    /// <summary>
    /// Uploads an artifact stream under the specified container and key.
    /// </summary>
    Task<string> UploadAsync(
        string container,
        string blobKey,
        Stream data,
        string contentType,
        ArtifactStorageCategory category = ArtifactStorageCategory.Export,
        CancellationToken ct = default
    );

    /// <summary>
    /// Downloads an artifact stream, or returns <see langword="null"/> if not found.
    /// </summary>
    Task<Stream?> DownloadAsync(string container, string blobKey, CancellationToken ct = default);

    /// <summary>
    /// Deletes an artifact object from storage.
    /// </summary>
    Task<bool> DeleteAsync(string container, string blobKey, CancellationToken ct = default);

    /// <summary>
    /// Deletes expired objects matching <paramref name="prefix"/> whose last modification timestamp
    /// is older than <paramref name="maxAge"/>, returning the number of deleted objects.
    /// </summary>
    Task<int> DeleteExpiredPrefixAsync(
        string container,
        string? prefix,
        TimeSpan maxAge,
        CancellationToken ct = default
    );

    /// <summary>
    /// Deletes expired objects matching <paramref name="prefix"/> using either <paramref name="overrideMaxAge"/>
    /// or the default retention window configured for <paramref name="category"/>.
    /// </summary>
    Task<int> DeleteExpiredPrefixAsync(
        string container,
        string? prefix,
        ArtifactStorageCategory category,
        TimeSpan? overrideMaxAge = null,
        CancellationToken ct = default
    );
}
