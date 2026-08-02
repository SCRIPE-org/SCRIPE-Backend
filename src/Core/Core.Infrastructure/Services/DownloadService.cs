using System.Security;
using System.Security.Cryptography;
using Core.Application.Abstractions;
using Core.Infrastructure.Settings;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Core.Application.Common;

namespace Core.Infrastructure.Services;

/// <summary>
/// Download service for serving files with resumable downloads.
/// </summary>
public sealed class DownloadService : IDownloadService
{
    private readonly FileSettings _settings;
    private readonly ICacheService _cacheService;
    private readonly ILogger<DownloadService> _logger;
    private readonly FileExtensionContentTypeProvider _contentTypeProvider;

    public DownloadService(
        IOptions<FileSettings> settings,
        ICacheService cacheService,
        ILogger<DownloadService> logger
    )
    {
        _settings = settings.Value;
        _cacheService = cacheService;
        _logger = logger;
        _contentTypeProvider = new FileExtensionContentTypeProvider();
    }

    public Task<DownloadInfo?> GetDownloadInfoAsync(string filePath, CancellationToken ct = default)
    {
        var fullPath = GetFullPath(filePath);

        if (!File.Exists(fullPath))
        {
            return Task.FromResult<DownloadInfo?>(null);
        }

        var fileInfo = new FileInfo(fullPath);
        var contentType = GetContentType(fullPath);
        var etag = GenerateETag(fileInfo);

        var result = new DownloadInfo(
            FileName: fileInfo.Name,
            ContentType: contentType,
            FileSize: fileInfo.Length,
            LastModified: fileInfo.LastWriteTimeUtc,
            ETag: etag
        );

        return Task.FromResult<DownloadInfo?>(result);
    }

    public Task<Stream?> GetFileStreamAsync(
        string filePath,
        long? rangeStart = null,
        long? rangeEnd = null,
        CancellationToken ct = default
    )
    {
        var fullPath = GetFullPath(filePath);

        if (!File.Exists(fullPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        var stream = new FileStream(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024, // 64KB buffer
            useAsync: true
        );

        if (rangeStart.HasValue)
        {
            stream.Seek(rangeStart.Value, SeekOrigin.Begin);
        }

        return Task.FromResult<Stream?>(stream);
    }

    public async Task<string> CreateDownloadSessionAsync(
        string filePath,
        TimeSpan? expiration = null,
        CancellationToken ct = default
    )
    {
        var sessionId = Guid.NewGuid().ToString("N");
        var exp = expiration ?? TimeSpan.FromHours(1);

        await _cacheService.SetAsync(
            $"download:session:{sessionId}",
            new DownloadSession(filePath, DateTime.UtcNow.Add(exp)),
            exp,
            ct
        );

        _logger.LogInformation(
            "Created download session {SessionId} for {FilePath}",
            sessionId,
            filePath
        );

        return sessionId;
    }

    public async Task<string?> ValidateSessionAsync(
        string sessionId,
        CancellationToken ct = default
    )
    {
        var session = await _cacheService.GetAsync<DownloadSession>(
            $"download:session:{sessionId}",
            ct
        );

        if (session is null || session.ExpiresAt < DateTime.UtcNow)
        {
            return null;
        }

        return session.FilePath;
    }

    private string GetFullPath(string filePath)
    {
        // Security: reject absolute/rooted paths outright — Path.Combine silently
        // discards the base path when the second argument is rooted (e.g. "C:\Windows\win.ini"
        // or "/etc/passwd"), which would otherwise defeat this check entirely.
        if (Path.IsPathRooted(filePath) || filePath.Contains(':'))
            throw new SecurityException($"Rejected rooted or drive-qualified path: '{filePath}'.");

        var baseDir = Path.GetFullPath(
            Path.Combine(_settings.StoragePath ?? "uploads", string.Empty) + Path.DirectorySeparatorChar
        );
        var fullPath = Path.GetFullPath(Path.Combine(baseDir, filePath.TrimStart('/', '\\')));

        if (!fullPath.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase))
            throw new SecurityException(
                $"Path traversal detected. '{filePath}' resolves outside the allowed directory."
            );

        return fullPath;
    }

    private string GetContentType(string filePath)
    {
        if (!_contentTypeProvider.TryGetContentType(filePath, out var contentType))
        {
            contentType = "application/octet-stream";
        }

        return contentType;
    }

    private static string GenerateETag(FileInfo fileInfo)
    {
        var data = $"{fileInfo.FullName}|{fileInfo.Length}|{fileInfo.LastWriteTimeUtc:O}";
        var hash = MD5.HashData(System.Text.Encoding.UTF8.GetBytes(data));
        return $"\"{Convert.ToHexString(hash)}\"";
    }
}

/// <summary>
/// Download session for secure temporary downloads.
/// </summary>
public sealed record DownloadSession(string FilePath, DateTime ExpiresAt);
