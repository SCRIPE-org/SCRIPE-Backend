using System.Collections.Concurrent;
using System.Security.Claims;
using Core.Application.Abstractions;
using Core.Application.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Upload service implementation with chunked upload support, tenant/caller binding, and bounded staging.
/// </summary>
public sealed class UploadService : IUploadService
{
    private const long MaxDefaultFileSizeBytes = 100L * 1024L * 1024L;
    private const long MaxVideoFileSizeBytes = 500L * 1024L * 1024L;
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(2);

    private static readonly HashSet<string> AllowedSchemes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image",
        "tenant-logo",
        "profile-image",
        "admin-image",
        "video",
        "pdf",
        "document",
    };

    private static readonly HashSet<string> AllowedExtensions = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".gif",
        ".webp",
        ".svg",
        ".ico",
        ".mp4",
        ".webm",
        ".mov",
        ".ogg",
        ".pdf",
        ".doc",
        ".docx",
        ".xls",
        ".xlsx",
        ".pptx",
    };

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHttpContextAccessor? _httpContextAccessor;
    private readonly ILogger<UploadService> _logger;
    private readonly ConcurrentDictionary<string, UploadSession> _sessions = new();

    /// <summary>Initializes a new singleton <see cref="UploadService"/> instance via DI scope factory.</summary>
    public UploadService(
        IServiceScopeFactory scopeFactory,
        ILogger<UploadService> logger,
        IHttpContextAccessor? httpContextAccessor = null
    )
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _httpContextAccessor = httpContextAccessor;
    }

    public Task<string> InitializeUploadAsync(
        string fileName,
        long fileSize,
        string scheme,
        CancellationToken cancellationToken = default
    )
    {
        PurgeExpiredSessions();

        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("File name is required.", nameof(fileName));

        var normalizedScheme = string.IsNullOrWhiteSpace(scheme) ? "document" : scheme.Trim();
        if (!AllowedSchemes.Contains(normalizedScheme))
            throw new InvalidOperationException($"Upload scheme '{scheme}' is not allowed.");

        var ext = Path.GetExtension(fileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
            throw new InvalidOperationException($"File extension '{ext}' is not allowed.");

        var maxBytes = string.Equals(normalizedScheme, "video", StringComparison.OrdinalIgnoreCase)
            ? MaxVideoFileSizeBytes
            : MaxDefaultFileSizeBytes;
        if (fileSize <= 0 || fileSize > maxBytes)
            throw new InvalidOperationException(
                $"File size must be between 1 and {maxBytes} bytes."
            );

        var (tenantId, userId) = ResolveCallerIdentity();
        var uploadId = Guid.NewGuid().ToString("N");
        var tempPath = Path.Combine(Path.GetTempPath(), $"upload_{uploadId}");

        var session = new UploadSession
        {
            UploadId = uploadId,
            FileName = fileName,
            TotalSize = fileSize,
            Scheme = normalizedScheme,
            TempPath = tempPath,
            TenantId = tenantId,
            UserId = userId,
            CreatedAt = DateTime.UtcNow,
        };

        _sessions[uploadId] = session;

        _logger.LogInformation(
            "Initialized upload {UploadId} for {FileName} ({Size} bytes)",
            uploadId,
            fileName,
            fileSize
        );

        return Task.FromResult(uploadId);
    }

    public async Task UploadChunkAsync(
        string uploadId,
        Stream chunk,
        long offset,
        CancellationToken cancellationToken = default
    )
    {
        PurgeExpiredSessions();
        var session =
            GetOwnedSession(uploadId)
            ?? throw new InvalidOperationException($"Upload {uploadId} not found");

        if (offset < 0 || offset != session.UploadedBytes)
        {
            throw new InvalidOperationException("Invalid chunk offset.");
        }

        if (
            chunk.CanSeek
            && (chunk.Length <= 0 || session.UploadedBytes + chunk.Length > session.TotalSize)
        )
        {
            throw new InvalidOperationException("Chunk exceeds declared total upload size.");
        }

        await using var fileStream = new FileStream(
            session.TempPath,
            offset == 0 ? FileMode.Create : FileMode.Append,
            FileAccess.Write
        );

        var remaining = session.TotalSize - session.UploadedBytes;
        var buffer = new byte[81920];
        int read;
        long chunkBytes = 0;
        while ((read = await chunk.ReadAsync(buffer, cancellationToken)) > 0)
        {
            chunkBytes += read;
            if (chunkBytes > remaining)
            {
                fileStream.Close();
                TryDeleteTempFile(session.TempPath);
                _sessions.TryRemove(uploadId, out _);
                throw new InvalidOperationException("Uploaded bytes exceed declared total size.");
            }
            await fileStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        session.UploadedBytes = fileStream.Length;

        _logger.LogDebug(
            "Uploaded chunk for {UploadId}: {Uploaded}/{Total} bytes",
            uploadId,
            session.UploadedBytes,
            session.TotalSize
        );
    }

    public async Task<string?> CompleteUploadAsync(
        string uploadId,
        CancellationToken cancellationToken = default
    )
    {
        var session = GetOwnedSession(uploadId);
        if (session is null)
        {
            return null;
        }

        if (session.UploadedBytes < session.TotalSize)
        {
            throw new InvalidOperationException("Upload is not complete");
        }

        string url;
        await using (
            var tempStream = new FileStream(session.TempPath, FileMode.Open, FileAccess.Read)
        )
        {
            using var scope = _scopeFactory.CreateScope();
            var scopedFileService = scope.ServiceProvider.GetRequiredService<IFileService>();
            url = await scopedFileService.SaveFileAsync(
                tempStream,
                session.FileName,
                session.Scheme,
                preferredFileName: null,
                cancellationToken: cancellationToken
            );
        }

        session.FinalUrl = url;
        session.Status = UploadStatus.Completed;

        // Clean up temp file
        TryDeleteTempFile(session.TempPath);

        _logger.LogInformation("Completed upload {UploadId} -> {Url}", uploadId, url);

        return url;
    }

    public Task<UploadStatusDto?> GetUploadStatusAsync(
        string uploadId,
        CancellationToken cancellationToken = default
    )
    {
        PurgeExpiredSessions();
        var session = GetOwnedSession(uploadId);
        if (session is null)
        {
            return Task.FromResult<UploadStatusDto?>(null);
        }

        var percentComplete =
            session.TotalSize > 0 ? (int)(session.UploadedBytes * 100 / session.TotalSize) : 0;

        return Task.FromResult<UploadStatusDto?>(
            new UploadStatusDto(
                session.UploadId,
                session.FileName,
                session.TotalSize,
                session.UploadedBytes,
                percentComplete,
                session.Status.ToString(),
                session.FinalUrl
            )
        );
    }

    public Task CancelUploadAsync(string uploadId, CancellationToken cancellationToken = default)
    {
        var session = GetOwnedSession(uploadId);
        if (session is not null && _sessions.TryRemove(uploadId, out _))
        {
            TryDeleteTempFile(session.TempPath);
            _logger.LogInformation("Cancelled upload {UploadId}", uploadId);
        }

        return Task.CompletedTask;
    }

    public async Task<string?> ConsumeAsync(
        string uploadId,
        CancellationToken cancellationToken = default
    )
    {
        var session = GetOwnedSession(uploadId);
        if (session is null || !_sessions.TryRemove(uploadId, out _))
        {
            return null;
        }

        if (session.Status != UploadStatus.Completed || session.FinalUrl == null)
        {
            // Complete it first if not already
            if (
                session.Status == UploadStatus.InProgress
                && session.UploadedBytes >= session.TotalSize
            )
            {
                _sessions[uploadId] = session;
                return await CompleteUploadAsync(uploadId, cancellationToken);
            }
            TryDeleteTempFile(session.TempPath);
            return null;
        }

        return session.FinalUrl;
    }

    private UploadSession? GetOwnedSession(string uploadId)
    {
        if (!Guid.TryParseExact(uploadId, "N", out _))
            return null;

        if (!_sessions.TryGetValue(uploadId, out var session))
            return null;

        if (DateTime.UtcNow - session.CreatedAt > SessionLifetime)
        {
            if (_sessions.TryRemove(uploadId, out _))
                TryDeleteTempFile(session.TempPath);
            return null;
        }

        var (callerTenantId, callerUserId) = ResolveCallerIdentity();
        if (
            _httpContextAccessor?.HttpContext is not null
            && (session.TenantId != callerTenantId || session.UserId != callerUserId)
        )
        {
            return null;
        }

        return session;
    }

    private (Guid? TenantId, Guid? UserId) ResolveCallerIdentity()
    {
        var user = _httpContextAccessor?.HttpContext?.User;
        if (user is null)
            return (null, null);

        var tidStr = user.FindFirst("tenantId")?.Value;
        Guid? tenantId = Guid.TryParse(tidStr, out var tid) ? tid : null;
        var uidStr = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        Guid? userId = Guid.TryParse(uidStr, out var uid) ? uid : null;
        return (tenantId, userId);
    }

    private void PurgeExpiredSessions()
    {
        var cutoff = DateTime.UtcNow - SessionLifetime;
        foreach (var (id, session) in _sessions)
        {
            if (session.CreatedAt < cutoff && _sessions.TryRemove(id, out _))
            {
                TryDeleteTempFile(session.TempPath);
            }
        }
    }

    private static void TryDeleteTempFile(string path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                File.Delete(path);
        }
        catch { }
    }

    private sealed class UploadSession
    {
        public string UploadId { get; init; } = null!;
        public string FileName { get; init; } = null!;
        public string Scheme { get; init; } = null!;
        public string TempPath { get; init; } = null!;
        public Guid? TenantId { get; init; }
        public Guid? UserId { get; init; }
        public long TotalSize { get; init; }
        public long UploadedBytes { get; set; }
        public DateTime CreatedAt { get; init; }
        public UploadStatus Status { get; set; } = UploadStatus.InProgress;
        public string? FinalUrl { get; set; }
    }

    private enum UploadStatus
    {
        InProgress,
        Completed,
        Cancelled,
    }
}
