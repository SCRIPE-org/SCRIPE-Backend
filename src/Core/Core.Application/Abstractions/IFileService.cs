using Core.Application.DTOs;

namespace Core.Application.Abstractions;

/// <summary>
/// File service abstraction for basic file operations.
/// </summary>
public interface IFileService
{
    /// <summary>
    /// Save a file to storage.
    /// </summary>
    /// <param name="stream">File content stream.</param>
    /// <param name="fileName">Original file name.</param>
    /// <param name="scheme">Storage scheme (image, video, pdf, etc.).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>URL path to access the file.</returns>
    Task<string> SaveFileAsync(
        Stream stream,
        string fileName,
        string scheme,
        string? preferredFileName = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Delete a file from storage.
    /// </summary>
    /// <param name="filePath">Path to the file.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task DeleteFileAsync(string filePath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Check if a file exists.
    /// </summary>
    Task<bool> FileExistsAsync(string filePath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get the absolute path for a relative file path.
    /// </summary>
    string GetAbsolutePath(string relativePath);
}
