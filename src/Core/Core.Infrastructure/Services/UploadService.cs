using System.Collections.Concurrent;
using Core.Application.Abstractions;
using Core.Application.DTOs;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Upload service implementation with chunked upload support.
/// </summary>
public sealed class UploadService : IUploadService
{
    private readonly IFileService _fileService;
    private readonly ILogger<UploadService> _logger;
    private readonly ConcurrentDictionary<string, UploadSession> _sessions = new();

    public UploadService(IFileService fileService, ILogger<UploadService> logger)
    {
        _fileService = fileService;
        _logger = logger;
    }

    public Task<string> InitializeUploadAsync(
        string fileName,
        long fileSize,
        string scheme,
        CancellationToken cancellationToken = default
    )
    {
        var uploadId = Guid.NewGuid().ToString("N");
        var tempPath = Path.Combine(Path.GetTempPath(), $"upload_{uploadId}");

        var session = new UploadSession
        {
            UploadId = uploadId,
            FileName = fileName,
            TotalSize = fileSize,
            Scheme = scheme,
            TempPath = tempPath,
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
        if (!_sessions.TryGetValue(uploadId, out var session))
        {
            throw new InvalidOperationException($"Upload {uploadId} not found");
        }

        await using var fileStream = new FileStream(
            session.TempPath,
            offset == 0 ? FileMode.Create : FileMode.Append,
            FileAccess.Write
        );

        await chunk.CopyToAsync(fileStream, cancellationToken);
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
        if (!_sessions.TryGetValue(uploadId, out var session))
        {
            return null;
        }

        if (session.UploadedBytes < session.TotalSize)
        {
            throw new InvalidOperationException("Upload is not complete");
        }

        // Move to permanent storage
        await using var tempStream = new FileStream(
            session.TempPath,
            FileMode.Open,
            FileAccess.Read
        );
        var url = await _fileService.SaveFileAsync(
            tempStream,
            session.FileName,
            session.Scheme,
            preferredFileName: null,
            cancellationToken: cancellationToken
        );

        session.FinalUrl = url;
        session.Status = UploadStatus.Completed;

        // Clean up temp file
        File.Delete(session.TempPath);

        _logger.LogInformation("Completed upload {UploadId} -> {Url}", uploadId, url);

        return url;
    }

    public Task<UploadStatusDto?> GetUploadStatusAsync(
        string uploadId,
        CancellationToken cancellationToken = default
    )
    {
        if (!_sessions.TryGetValue(uploadId, out var session))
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
        if (_sessions.TryRemove(uploadId, out var session))
        {
            if (File.Exists(session.TempPath))
            {
                File.Delete(session.TempPath);
            }
            _logger.LogInformation("Cancelled upload {UploadId}", uploadId);
        }

        return Task.CompletedTask;
    }

    public async Task<string?> ConsumeAsync(
        string uploadId,
        CancellationToken cancellationToken = default
    )
    {
        if (!_sessions.TryRemove(uploadId, out var session))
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
            return null;
        }

        return session.FinalUrl;
    }

    private sealed class UploadSession
    {
        public string UploadId { get; init; } = null!;
        public string FileName { get; init; } = null!;
        public string Scheme { get; init; } = null!;
        public string TempPath { get; init; } = null!;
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
