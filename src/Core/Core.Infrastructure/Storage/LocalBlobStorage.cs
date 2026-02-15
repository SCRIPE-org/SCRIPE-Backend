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

        var filePath = Path.Combine(dirPath, fileName);

        using var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write);
        data.CopyTo(fileStream);

        var url = $"{_settings.RequestPath}/{resolvedContainer}/{fileName}";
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
        return Path.Combine(_rootPath, resolvedContainer, fileName);
    }

    private string ResolveContainer(string container) =>
        string.IsNullOrEmpty(_settings.ContainerPrefix)
            ? container
            : $"{_settings.ContainerPrefix}{container}";
}
