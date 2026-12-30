using System.Text.RegularExpressions;
using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// URL parsing, size-bounded file loading, and path resolution for <see cref="FileService"/>.
/// </summary>
public sealed partial class FileService
{
    private bool IsCloudUrl(string path)
    {
        if (
            string.IsNullOrWhiteSpace(path)
            || _blobStorageSettings.Provider.Equals("Local", StringComparison.OrdinalIgnoreCase)
        )
        {
            return false;
        }

        if (
            !path.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            && !path.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        )
        {
            return false;
        }

        return Uri.TryCreate(path, UriKind.Absolute, out var uri) && IsAllowedCloudStorageHost(uri);
    }

    private bool IsAllowedCloudStorageHost(Uri uri)
    {
        if (string.IsNullOrWhiteSpace(uri.Host))
            return false;

        var provider = _blobStorageSettings.Provider ?? string.Empty;
        if (provider.Equals("MinIO", StringComparison.OrdinalIgnoreCase))
        {
            var endpoint = _blobStorageSettings.ConnectionString?.Trim();
            if (string.IsNullOrEmpty(endpoint))
                return false;
            var configuredHost = endpoint.Split(':', '/')[0];
            return uri.Host.Equals(configuredHost, StringComparison.OrdinalIgnoreCase);
        }

        if (provider.Equals("AzureBlob", StringComparison.OrdinalIgnoreCase))
            return uri.Host.EndsWith(".blob.core.windows.net", StringComparison.OrdinalIgnoreCase);

        if (provider.Equals("AwsS3", StringComparison.OrdinalIgnoreCase))
            return uri.Host.EndsWith(".amazonaws.com", StringComparison.OrdinalIgnoreCase);

        return false;
    }

    private (string Container, string FileName)? ParseUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return null;

        var unescaped = Uri.UnescapeDataString(uri.AbsolutePath);
        if (
            unescaped.Contains("..", StringComparison.Ordinal)
            || unescaped.Contains('\\')
            || unescaped.Any(char.IsControl)
        )
        {
            return null;
        }

        var parts = unescaped.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
            return null;

        var startIndex = 0;
        if (
            !string.IsNullOrEmpty(_blobStorageSettings.BucketName)
            && parts[0].Equals(_blobStorageSettings.BucketName, StringComparison.OrdinalIgnoreCase)
        )
        {
            startIndex = 1;
        }

        if (parts.Length - startIndex < 2)
            return null;

        var container = parts[startIndex];
        if (!SafeContainerRegex().IsMatch(container))
            return null;

        var fileName = string.Join("/", parts.Skip(startIndex + 1));
        if (string.IsNullOrWhiteSpace(fileName) || fileName is "." or "..")
            return null;

        return (container, fileName);
    }

    public string GetAbsolutePath(string relativePath)
    {
        relativePath = relativePath.Replace('\\', '/');

        if (relativePath.StartsWith("/api/files/user-images", StringComparison.OrdinalIgnoreCase))
        {
            relativePath =
                "FileHost/profile-images" + relativePath["/api/files/user-images".Length..];
        }
        else if (
            relativePath.StartsWith("api/files/user-images", StringComparison.OrdinalIgnoreCase)
        )
        {
            relativePath =
                "FileHost/profile-images" + relativePath["api/files/user-images".Length..];
        }
        else if (
            relativePath.StartsWith("/FileHost/user-images", StringComparison.OrdinalIgnoreCase)
        )
        {
            relativePath =
                "FileHost/profile-images" + relativePath["/FileHost/user-images".Length..];
        }
        else if (
            relativePath.StartsWith("FileHost/user-images", StringComparison.OrdinalIgnoreCase)
        )
        {
            relativePath =
                "FileHost/profile-images" + relativePath["FileHost/user-images".Length..];
        }
        else
        {
            foreach (var settings in _schemeSettings.Values)
            {
                if (
                    !string.IsNullOrEmpty(settings.RequestPath)
                    && relativePath.StartsWith(
                        settings.RequestPath,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    relativePath = relativePath.Replace(
                        settings.RequestPath,
                        settings.StoragePath!,
                        StringComparison.OrdinalIgnoreCase
                    );
                    break;
                }
            }
        }

        var cleanPath = relativePath.TrimStart('/');
        return Path.Combine(_environment.ContentRootPath, cleanPath);
    }

    /// <inheritdoc />
    public async Task<FileContent?> LoadFileAsync(
        string fileUrl,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            if (string.IsNullOrWhiteSpace(fileUrl))
                return null;

            if (
                fileUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || fileUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            )
            {
                if (!IsCloudUrl(fileUrl))
                {
                    _logger.LogWarning(
                        "Rejected external or non-cloud URL in LoadFileAsync: {Url}",
                        fileUrl
                    );
                    return null;
                }

                var parsed = ParseUrl(fileUrl);
                if (parsed == null)
                    return null;

                await using var stream = await _blobStorage.DownloadAsync(
                    parsed.Value.Container,
                    parsed.Value.FileName,
                    cancellationToken
                );
                if (stream == null)
                    return null;

                var cloudContent = await ReadBoundedStreamAsync(stream, cancellationToken);
                if (cloudContent == null)
                {
                    _logger.LogWarning(
                        "Cloud file exceeds maximum load size ({MaxBytes} bytes): {Url}",
                        MaxLoadedFileBytes,
                        fileUrl
                    );
                    return null;
                }

                var cloudExt = Path.GetExtension(parsed.Value.FileName).ToLowerInvariant();
                return new FileContent(
                    Path.GetFileName(parsed.Value.FileName),
                    cloudContent,
                    GetContentType(cloudExt)
                );
            }

            if (
                fileUrl.Contains("..", StringComparison.Ordinal)
                || fileUrl.Contains('\\')
                || fileUrl.Any(char.IsControl)
            )
            {
                _logger.LogWarning(
                    "Path traversal attempt blocked in LoadFileAsync: {Url}",
                    fileUrl
                );
                return null;
            }

            var relativePath = fileUrl.TrimStart('/');
            if (relativePath.StartsWith("files/", StringComparison.OrdinalIgnoreCase))
            {
                relativePath = "FileHost/" + relativePath["files/".Length..];
            }

            var lookupPath = relativePath.StartsWith('/') ? relativePath : "/" + relativePath;
            var fileHostRoot = Path.GetFullPath(
                Path.Combine(_environment.ContentRootPath, "FileHost")
            );
            var filePath = Path.GetFullPath(GetAbsolutePath(lookupPath));

            if (
                !filePath.StartsWith(
                    fileHostRoot + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                _logger.LogWarning(
                    "Path traversal attempt blocked: {Url} resolved to {Path}",
                    fileUrl,
                    filePath
                );
                return null;
            }

            var fileInfo = new FileInfo(filePath);
            if (!fileInfo.Exists)
            {
                _logger.LogWarning("File not found at {Path} for URL {Url}", filePath, fileUrl);
                return null;
            }

            if (fileInfo.Length > MaxLoadedFileBytes)
            {
                _logger.LogWarning(
                    "File at {Path} ({Size} bytes) exceeds 10 MB load cap.",
                    filePath,
                    fileInfo.Length
                );
                return null;
            }

            var fileName = Path.GetFileName(filePath);
            var content = await File.ReadAllBytesAsync(filePath, cancellationToken);
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            return new FileContent(fileName, content, GetContentType(ext));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load file from URL: {Url}", fileUrl);
            return null;
        }
    }

    private static async Task<byte[]?> ReadBoundedStreamAsync(Stream stream, CancellationToken ct)
    {
        if (stream.CanSeek && stream.Length > MaxLoadedFileBytes)
            return null;

        using var ms = new MemoryStream();
        var buffer = new byte[81920];
        long totalRead = 0;
        int read;
        while ((read = await stream.ReadAsync(buffer, ct)) > 0)
        {
            totalRead += read;
            if (totalRead > MaxLoadedFileBytes)
                return null;
            ms.Write(buffer, 0, read);
        }
        return ms.ToArray();
    }

    [GeneratedRegex(@"^[a-zA-Z0-9][a-zA-Z0-9_-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeContainerRegex();
}
