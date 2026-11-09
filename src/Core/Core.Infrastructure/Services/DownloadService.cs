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
public sealed class DownloadService : IDownloadService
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

        // Every path this method returns must stay inside the content root — both
        // resolution strategies below only ever combine into subdirectories of it.
        var baseDir = Path.GetFullPath(
            Path.TrimEndingDirectorySeparator(_environment.ContentRootPath)
                + Path.DirectorySeparatorChar
        );

        // IFileService.GetAbsolutePath already owns the one correct, proven mapping from a
        // stored RequestPath-shaped value back to its real on-disk FileHost/... location —
        // SaveFileAsync/DeleteFileAsync/FileExistsAsync all rely on it. Resolve through it
        // here too instead of re-deriving the same mapping a second, divergent way.
        //
        // Its scheme matching only recognizes a RequestPath prefix in the exact shape it
        // was configured with, and every scheme in this app's appsettings.json carries a
        // leading '/' (e.g. "/api/files/tenant-logos"). DownloadService uniquely feeds it
        // both shapes, depending on entry point: GET /api/v1/downloads/{*filePath} strips
        // the leading slash via ASP.NET Core's own catch-all route binding, while the
        // session flow (CreateDownloadSessionAsync -> ValidateSessionAsync) round-trips
        // whatever was originally stored, verbatim, through the cache — always WITH a
        // leading slash, since that is exactly what SaveFileAsync returned. Normalize to the
        // canonical leading-slash shape here (only for this lookup; the traversal guard
        // below still runs against the untouched original) so both entry points resolve
        // identically instead of only the session-flow's shape matching.
        var schemeLookupPath = filePath.StartsWith('/') ? filePath : "/" + filePath;
        var schemeCandidate = ResolveWithinBaseDir(
            _fileService.GetAbsolutePath(schemeLookupPath),
            baseDir,
            filePath
        );
        if (File.Exists(schemeCandidate))
        {
            return schemeCandidate;
        }

        // Media's chunked-upload flow (UploadChunkCommand) is a second, older storage
        // convention IFileService knows nothing about: it writes to
        // {ContentRoot}/wwwroot/uploads/{tenantId}/{file} and hands back the web-root-relative
        // public path "/uploads/{tenantId}/{file}" — the plain ASP.NET Core static-file
        // convention (relative to WebRootPath, not to any IFileService scheme). No scheme
        // RequestPath matches that shape, so GetAbsolutePath above resolves it to a path that
        // doesn't exist. Fall back to resolving the same request directly against the web
        // root before reporting the file as missing.
        var webRoot =
            _environment.WebRootPath ?? Path.Combine(_environment.ContentRootPath, "wwwroot");
        var webRootRelative = filePath.Replace('\\', '/').TrimStart('/');
        var webRootCandidate = ResolveWithinBaseDir(
            Path.Combine(webRoot, webRootRelative),
            baseDir,
            filePath
        );

        return File.Exists(webRootCandidate) ? webRootCandidate : schemeCandidate;
    }

    /// <summary>
    /// Canonicalizes <paramref name="candidatePath"/> and guarantees it did not escape
    /// <paramref name="baseDir"/> (a trailing-separator-qualified content-root path).
    /// <see cref="IFileService.GetAbsolutePath"/> builds its result with
    /// <see cref="Path.Combine(string, string)"/>, which never resolves ".." segments, so an
    /// unresolved traversal sequence would otherwise survive all the way to
    /// <see cref="File.Exists(string?)"/> / the returned <see cref="FileStream"/> untouched.
    /// </summary>
    private static string ResolveWithinBaseDir(
        string candidatePath,
        string baseDir,
        string originalFilePath
    )
    {
        var fullPath = Path.GetFullPath(candidatePath);
        var baseDirWithoutSeparator = baseDir[..^1];

        var staysWithinBaseDir =
            fullPath.Equals(baseDirWithoutSeparator, StringComparison.OrdinalIgnoreCase)
            || fullPath.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase);

        if (!staysWithinBaseDir)
        {
            throw new SecurityException(
                $"Path traversal detected. '{originalFilePath}' resolves outside the allowed directory."
            );
        }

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
