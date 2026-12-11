using Core.Application.Abstractions;
using Core.Application.Documents;

namespace Core.Infrastructure.Storage;

/// <summary>
/// Categorized artifact storage service built over <see cref="IBlobStorage"/> with
/// per-category retention windows and prefix-scoped expiry cleanup.
/// </summary>
public sealed class ArtifactStorageService : IArtifactStorageService
{
    private readonly IBlobStorage _blobStorage;
    private readonly IDateTimeProvider _clock;

    public ArtifactStorageService(IBlobStorage blobStorage, IDateTimeProvider? clock = null)
    {
        _blobStorage = blobStorage ?? throw new ArgumentNullException(nameof(blobStorage));
        _clock = clock ?? new DateTimeProvider();
    }

    /// <summary>
    /// Resolves the default retention duration for a given <see cref="ArtifactStorageCategory"/>.
    /// </summary>
    public static TimeSpan GetDefaultRetention(ArtifactStorageCategory category) =>
        category switch
        {
            ArtifactStorageCategory.Staging => TimeSpan.FromHours(24),
            ArtifactStorageCategory.Export => TimeSpan.FromHours(48),
            ArtifactStorageCategory.Report => TimeSpan.FromHours(72),
            ArtifactStorageCategory.Dsr => TimeSpan.FromDays(7),
            ArtifactStorageCategory.RejectedWorkbook => TimeSpan.FromHours(48),
            _ => TimeSpan.FromHours(48),
        };

    /// <inheritdoc />
    public Task<string> UploadAsync(
        string container,
        string blobKey,
        Stream data,
        string contentType,
        ArtifactStorageCategory category = ArtifactStorageCategory.Export,
        CancellationToken ct = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(container);
        ArgumentException.ThrowIfNullOrWhiteSpace(blobKey);
        ArgumentNullException.ThrowIfNull(data);

        return _blobStorage.UploadAsync(container, blobKey, data, contentType, ct);
    }

    /// <inheritdoc />
    public Task<Stream?> DownloadAsync(
        string container,
        string blobKey,
        CancellationToken ct = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(container);
        ArgumentException.ThrowIfNullOrWhiteSpace(blobKey);

        return _blobStorage.DownloadAsync(container, blobKey, ct);
    }

    /// <inheritdoc />
    public Task<bool> DeleteAsync(string container, string blobKey, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(container);
        ArgumentException.ThrowIfNullOrWhiteSpace(blobKey);

        return _blobStorage.DeleteAsync(container, blobKey, ct);
    }

    /// <inheritdoc />
    public async Task<int> DeleteExpiredPrefixAsync(
        string container,
        string? prefix,
        TimeSpan maxAge,
        CancellationToken ct = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(container);
        if (maxAge < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxAge),
                "Retention maxAge cannot be negative."
            );
        }

        var items = await _blobStorage.ListAsync(container, prefix, ct);
        if (items.Count == 0)
        {
            return 0;
        }

        var cutoffUtc = new DateTimeOffset(_clock.UtcNow, TimeSpan.Zero).Subtract(maxAge);
        var deleted = 0;

        foreach (var item in items)
        {
            ct.ThrowIfCancellationRequested();
            if (item.LastModifiedUtc is { } modifiedUtc && modifiedUtc <= cutoffUtc)
            {
                if (await _blobStorage.DeleteAsync(container, item.Key, ct))
                {
                    deleted++;
                }
            }
        }

        return deleted;
    }

    /// <inheritdoc />
    public Task<int> DeleteExpiredPrefixAsync(
        string container,
        string? prefix,
        ArtifactStorageCategory category,
        TimeSpan? overrideMaxAge = null,
        CancellationToken ct = default
    ) =>
        DeleteExpiredPrefixAsync(
            container,
            prefix,
            overrideMaxAge ?? GetDefaultRetention(category),
            ct
        );
}
