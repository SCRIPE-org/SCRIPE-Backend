using System.Security;
using Core.Application.Abstractions;
using Core.Infrastructure.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Storage;

/// <summary>
/// Local filesystem blob storage provider.
/// Files are stored under {ContentRoot}/{BasePath}/{container}/{fileName}.
/// </summary>
public sealed class LocalBlobStorage : IBlobStorage
{
    private readonly BlobStorageSettings _settings;
    private readonly string _rootPath;
    private readonly ILogger<LocalBlobStorage> _logger;

    public LocalBlobStorage(
        IOptions<BlobStorageSettings> settings,
        IWebHostEnvironment env,
        ILogger<LocalBlobStorage> logger
    )
    {
        _settings = settings.Value;
        _rootPath = Path.Combine(env.ContentRootPath, _settings.BasePath);
        _logger = logger;
    }

    public Task<string> UploadAsync(
        string container,
        string fileName,
        Stream data,
        string? contentType = null,
        CancellationToken ct = default
    )
    {
        var resolvedContainer = ResolveContainer(container);
        var dirPath = Path.Combine(_rootPath, resolvedContainer);
        Directory.CreateDirectory(dirPath);

        // S0.1: Sanitize fileName to prevent path traversal
        var safeFileName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeFileName))
            throw new ArgumentException("Invalid file name.", nameof(fileName));

        var filePath = SafeResolvePath(dirPath, safeFileName);

        using var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write);
        data.CopyTo(fileStream);

        var url = $"{_settings.RequestPath}/{resolvedContainer}/{safeFileName}";
        _logger.LogDebug("Uploaded blob to local: {Path}", filePath);

        return Task.FromResult(url);
    }

    public Task<Stream?> DownloadAsync(
        string container,
        string fileName,
        CancellationToken ct = default
    )
    {
        var filePath = GetFilePath(container, fileName);

        if (!File.Exists(filePath))
            return Task.FromResult<Stream?>(null);

        Stream stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult<Stream?>(stream);
    }

    public Task<bool> DeleteAsync(string container, string fileName, CancellationToken ct = default)
    {
        var filePath = GetFilePath(container, fileName);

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
        var resolvedContainer = ResolveContainer(container);
        var url = $"{_settings.RequestPath}/{resolvedContainer}/{fileName}";
        return Task.FromResult(url);
    }

    public Task<bool> ExistsAsync(string container, string fileName, CancellationToken ct = default)
    {
        var filePath = GetFilePath(container, fileName);
        return Task.FromResult(File.Exists(filePath));
    }

    private string GetFilePath(string container, string fileName)
    {
        var resolvedContainer = ResolveContainer(container);
        var containerDir = Path.Combine(_rootPath, resolvedContainer);

        // S0.1: Sanitize fileName to prevent path traversal
        var safeFileName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeFileName))
            throw new ArgumentException("Invalid file name.", nameof(fileName));

        return SafeResolvePath(containerDir, safeFileName);
    }

    /// <summary>
    /// Validates that the resolved file path stays within the allowed directory.
    /// Prevents path traversal attacks (e.g., "../../etc/passwd").
    /// </summary>
    private static string SafeResolvePath(string baseDir, string fileName)
    {
        var normalizedBase = Path.GetFullPath(baseDir + Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(baseDir, fileName));

        if (!fullPath.StartsWith(normalizedBase, StringComparison.OrdinalIgnoreCase))
            throw new SecurityException(
                $"Path traversal detected. File name '{fileName}' resolves outside the allowed directory."
            );

        return fullPath;
    }

    private string ResolveContainer(string container) =>
        string.IsNullOrEmpty(_settings.ContainerPrefix)
            ? container
            : $"{_settings.ContainerPrefix}{container}";
}
