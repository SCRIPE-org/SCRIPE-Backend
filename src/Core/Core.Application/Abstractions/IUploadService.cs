using Core.Application.DTOs;

namespace Core.Application.Abstractions;

/// <summary>
/// Upload service abstraction for chunked file uploads.
/// </summary>
public interface IUploadService
{
    /// <summary>
    /// Initialize a new upload session.
    /// </summary>
    /// <param name="fileName">Original file name.</param>
    /// <param name="fileSize">Total file size in bytes.</param>
    /// <param name="scheme">Storage scheme (image, video, pdf, etc.).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Upload ID for subsequent chunk uploads.</returns>
    Task<string> InitializeUploadAsync(
        string fileName,
        long fileSize,
        string scheme,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Upload a chunk of data.
    /// </summary>
    /// <param name="uploadId">Upload session ID.</param>
    /// <param name="chunk">Chunk data stream.</param>
    /// <param name="offset">Byte offset of this chunk.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task UploadChunkAsync(
        string uploadId,
        Stream chunk,
        long offset,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Complete an upload and get the final URL.
    /// </summary>
    /// <param name="uploadId">Upload session ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>URL to access the uploaded file.</returns>
    Task<string?> CompleteUploadAsync(
        string uploadId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Get the status of an upload.
    /// </summary>
    Task<UploadStatusDto?> GetUploadStatusAsync(
        string uploadId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Cancel and clean up an upload.
    /// </summary>
    Task CancelUploadAsync(string uploadId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Consume an upload (mark as used) and return the final URL.
    /// </summary>
    Task<string?> ConsumeAsync(string uploadId, CancellationToken cancellationToken = default);
}
