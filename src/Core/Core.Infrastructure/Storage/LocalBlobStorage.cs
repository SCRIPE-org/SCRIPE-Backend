using System.Security;
using System.Text.RegularExpressions;
using Core.Application.Abstractions;
using Core.Infrastructure.Settings;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Storage;

/// <summary>
/// Local filesystem blob storage provider.
/// Files are stored under {ContentRoot}/{BasePath}/{container}/{relativePath}.
/// </summary>
public sealed partial class LocalBlobStorage : IBlobStorage
{
    private readonly BlobStorageSettings _settings;
    private readonly string _rootPath;
    private readonly ILogger<LocalBlobStorage> _logger;

    public LocalBlobStorage(
        IOptions<BlobStorageSettings> settings,
        IHostEnvironment env,
        ILogger<LocalBlobStorage> logger
    )
    {
        _settings = settings.Value;
        _rootPath = Path.Combine(env.ContentRootPath, _settings.BasePath);
        _logger = logger;
    }

    public async Task<string> UploadAsync(
        string container,
        string fileName,
        Stream data,
        string? contentType = null,
        CancellationToken ct = default
    )
    {
        var (resolvedContainer, filePath, urlRelativePath) = ResolvePaths(container, fileName);
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        await using var fileStream = new FileStream(
            filePath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            81920,
            useAsync: true
        );
        await data.CopyToAsync(fileStream, ct);
        await fileStream.FlushAsync(ct);

        var url = BuildUrl(resolvedContainer, urlRelativePath);
        _logger.LogDebug("Uploaded blob to local: {Path}", filePath);

        return url;
    }

    public Task<Stream?> DownloadAsync(
        string container,
        string fileName,
        CancellationToken ct = default
    )
    {
        var (_, filePath, _) = ResolvePaths(container, fileName);

        if (!File.Exists(filePath))
            return Task.FromResult<Stream?>(null);

        Stream stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            81920,
            useAsync: true
        );
        return Task.FromResult<Stream?>(stream);
    }

    public Task<bool> DeleteAsync(string container, string fileName, CancellationToken ct = default)
    {
        var (_, filePath, _) = ResolvePaths(container, fileName);

        if (!File.Exists(filePath))
            return Task.FromResult(false);

        File.Delete(filePath);
        _logger.LogDebug("Deleted local blob: {Path}", filePath);
        return Task.FromResult(true);
    }

    public Task<string> GetUrlAsync(
        string container,
        string fileName,
        TimeSpan? expiry = null,
        CancellationToken ct = default
    )
    {
        var (resolvedContainer, _, urlRelativePath) = ResolvePaths(container, fileName);
        return Task.FromResult(BuildUrl(resolvedContainer, urlRelativePath));
    }

    public Task<bool> ExistsAsync(string container, string fileName, CancellationToken ct = default)
    {
        var (_, filePath, _) = ResolvePaths(container, fileName);
        return Task.FromResult(File.Exists(filePath));
    }

    public Task<IReadOnlyList<BlobObjectSummary>> ListAsync(
        string container,
        string? prefix = null,
        CancellationToken ct = default
    )
    {
        var resolvedContainer = ResolveContainer(container);
        var containerDir = SafeResolvePath(_rootPath, resolvedContainer);

        var normalizedPrefix = string.Empty;
        if (!string.IsNullOrWhiteSpace(prefix))
        {
            var trimmed = prefix.Trim().TrimStart('/');
            if (trimmed.Contains("..", StringComparison.Ordinal))
            {
                throw new SecurityException($"Path traversal detected in blob prefix '{prefix}'.");
            }
            normalizedPrefix = trimmed.Replace('\\', '/');
        }

        if (!Directory.Exists(containerDir))
            return Task.FromResult<IReadOnlyList<BlobObjectSummary>>([]);

        var results = new List<BlobObjectSummary>();
        foreach (
            var file in Directory.EnumerateFiles(containerDir, "*", SearchOption.AllDirectories)
        )
        {
            ct.ThrowIfCancellationRequested();
            var relKey = Path.GetRelativePath(containerDir, file).Replace('\\', '/');
            if (
                string.IsNullOrEmpty(normalizedPrefix)
                || relKey.StartsWith(normalizedPrefix, StringComparison.OrdinalIgnoreCase)
            )
            {
                var lastWriteUtc = File.GetLastWriteTimeUtc(file);
                results.Add(
                    new BlobObjectSummary(
                        relKey,
                        new DateTimeOffset(DateTime.SpecifyKind(lastWriteUtc, DateTimeKind.Utc))
                    )
                );
            }
        }

        return Task.FromResult<IReadOnlyList<BlobObjectSummary>>(results);
    }

    private (string ResolvedContainer, string FilePath, string UrlRelativePath) ResolvePaths(
        string container,
        string fileName
    )
    {
        var resolvedContainer = ResolveContainer(container);
        var containerDir = SafeResolvePath(_rootPath, resolvedContainer);
        var (physicalSubPath, urlRelativePath) = NormalizeRelativePath(fileName);
        var filePath = SafeResolvePath(containerDir, physicalSubPath);
        return (resolvedContainer, filePath, urlRelativePath);
    }

    private string BuildUrl(string resolvedContainer, string urlRelativePath)
    {
        var basePath = (_settings.RequestPath ?? string.Empty).TrimEnd('/');
        return $"{basePath}/{resolvedContainer}/{urlRelativePath}";
    }

    private static (string PhysicalSubPath, string UrlRelativePath) NormalizeRelativePath(
        string fileName
    )
    {
        if (string.IsNullOrWhiteSpace(fileName) || fileName.IndexOf('\0') >= 0)
            throw new ArgumentException("Invalid file name.", nameof(fileName));

        if (
            Path.IsPathRooted(fileName)
            || fileName.StartsWith('/')
            || fileName.StartsWith('\\')
            || fileName.Contains(':')
        )
        {
            throw new SecurityException(
                $"Rooted paths are not permitted in blob storage: '{fileName}'."
            );
        }

        var rawSegments = fileName.Split(['/', '\\'], StringSplitOptions.None);
        var cleanSegments = new List<string>(rawSegments.Length);
        var invalidChars = Path.GetInvalidFileNameChars();

        foreach (var rawSegment in rawSegments)
        {
            var seg = rawSegment.Trim();
            if (seg == "..")
                throw new SecurityException(
                    $"Path traversal detected. File name '{fileName}' resolves outside the allowed directory."
                );
            if (string.IsNullOrEmpty(seg) || seg == ".")
                throw new ArgumentException("Invalid file path segment.", nameof(fileName));
            if (seg.IndexOfAny(invalidChars) >= 0)
                throw new ArgumentException(
                    "File path contains invalid characters.",
                    nameof(fileName)
                );

            cleanSegments.Add(seg);
        }

        return (Path.Combine([.. cleanSegments]), string.Join('/', cleanSegments));
    }

    /// <summary>
    /// Validates that the resolved file or container path stays strictly within the base directory.
    /// </summary>
    private static string SafeResolvePath(string baseDir, string relativeSubPath)
    {
        var normalizedBase = Path.GetFullPath(baseDir + Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(baseDir, relativeSubPath));

        if (!fullPath.StartsWith(normalizedBase, StringComparison.OrdinalIgnoreCase))
            throw new SecurityException(
                $"Path traversal detected. Path '{relativeSubPath}' resolves outside the allowed directory."
            );

        return fullPath;
    }

    private string ResolveContainer(string container)
    {
        if (string.IsNullOrWhiteSpace(container) || !SafeContainerNameRegex().IsMatch(container))
        {
            throw new SecurityException($"Invalid or unsafe blob container name: '{container}'.");
        }

        var prefixed = string.IsNullOrEmpty(_settings.ContainerPrefix)
            ? container
            : $"{_settings.ContainerPrefix}{container}";

        if (!SafeContainerNameRegex().IsMatch(prefixed))
        {
            throw new SecurityException(
                $"Invalid or unsafe prefixed blob container name: '{prefixed}'."
            );
        }

        return prefixed;
    }

    [GeneratedRegex(@"^[a-zA-Z0-9][a-zA-Z0-9_-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeContainerNameRegex();
}
