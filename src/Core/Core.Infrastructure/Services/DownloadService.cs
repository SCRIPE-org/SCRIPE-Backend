using System.Security;
using System.Security.Cryptography;
using Core.Application.Abstractions;
using Core.Application.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Download service for serving files with resumable downloads.
/// </summary>
public sealed partial class DownloadService : IDownloadService
{
    private readonly IFileService _fileService;
    private readonly IWebHostEnvironment _environment;
    private readonly ICacheService _cacheService;
    private readonly ILogger<DownloadService> _logger;
    private readonly FileExtensionContentTypeProvider _contentTypeProvider;

    public DownloadService(
        IFileService fileService,
        IWebHostEnvironment environment,
        ICacheService cacheService,
        ILogger<DownloadService> logger
    )
    {
        _fileService = fileService;
        _environment = environment;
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
        // Security: reject genuinely dangerous absolute paths outright — drive-qualified
        // (e.g. "C:\Windows\win.ini") or UNC ("\\server\share\..." / "//server/share/...").
        // Path.Combine silently discards the base path when the second argument is one of
        // these, which would otherwise defeat every check below.
        //
        // A single leading '/' or '\' is deliberately NOT rejected here, even though
        // Path.IsPathRooted(...) calls that "rooted" (rooted-to-the-current-drive on
        // Windows, absolute on Unix — confirmed empirically on this runtime, not assumed).
        // Every value this service legitimately receives is shaped exactly like that:
        // IFileService's own RequestPath URLs (e.g. "/api/files/tenant-logos/x.png" — tenant
        // logos, avatars, email images/attachments, generic uploads) and Media's
        // chunked-upload PublicUrl ("/uploads/{tenantId}/{file}") both start with a single
        // '/'. Rejecting that outright used to throw for every one of those callers whose
        // stored value round-trips verbatim through a download session (e.g.
        // CustomizationController's anonymous branding-session mint) instead of through
        // ASP.NET Core's leading-slash-stripping route binding. It is fully re-rooted
        // against our own base directory below and can never resolve outside it — see
        // ResolveWithinBaseDir.
        if (
            filePath.Contains(':')
            || filePath.StartsWith('\\')
            || filePath.StartsWith("//", StringComparison.Ordinal)
        )
        {
            throw new SecurityException($"Rejected rooted or drive-qualified path: '{filePath}'.");
        }

        // Enforce strict dual-root confinement:
        //   1. IFileService schemes MUST resolve strictly inside {ContentRoot}/FileHost/
        //   2. Chunked Media uploads MUST resolve strictly inside {WebRoot}/uploads/
        // Arbitrary paths inside ContentRootPath (e.g. appsettings.json) or WebRootPath outside
        // /uploads/ are rejected with SecurityException.
        var fileHostRoot = Path.GetFullPath(
            Path.TrimEndingDirectorySeparator(
                Path.Combine(_environment.ContentRootPath, "FileHost")
            ) + Path.DirectorySeparatorChar
        );
        var webRoot =
            _environment.WebRootPath ?? Path.Combine(_environment.ContentRootPath, "wwwroot");
        var uploadsRoot = Path.GetFullPath(
            Path.TrimEndingDirectorySeparator(Path.Combine(webRoot, "uploads"))
                + Path.DirectorySeparatorChar
        );

        var schemeLookupPath = filePath.StartsWith('/') ? filePath : "/" + filePath;
        var schemeCandidate = TryResolveWithinRoot(
            _fileService.GetAbsolutePath(schemeLookupPath),
            fileHostRoot
        );
        if (schemeCandidate is not null && File.Exists(schemeCandidate))
        {
            return schemeCandidate;
        }

        var webRootRelative = filePath.Replace('\\', '/').TrimStart('/');
        var webRootCandidate = TryResolveWithinRoot(
            Path.Combine(webRoot, webRootRelative),
            uploadsRoot
        );
        if (webRootCandidate is not null && File.Exists(webRootCandidate))
        {
            return webRootCandidate;
        }

        if (schemeCandidate is not null)
        {
            return schemeCandidate;
        }

        if (webRootCandidate is not null)
        {
            return webRootCandidate;
        }

        throw new SecurityException(
            $"Path outside allowed storage roots ('FileHost' or 'wwwroot/uploads') detected: '{filePath}'."
        );
    }

    private static string? TryResolveWithinRoot(string candidatePath, string allowedRoot)
    {
        var resolved = Path.GetFullPath(candidatePath);
        return resolved.StartsWith(allowedRoot, StringComparison.OrdinalIgnoreCase)
            ? resolved
            : null;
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
