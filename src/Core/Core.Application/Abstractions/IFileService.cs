using Core.Application.DTOs;

namespace Core.Application.Abstractions;

/// <summary>
/// Represents a file loaded from storage.
/// </summary>
public sealed record FileContent(string FileName, byte[] Content, string ContentType);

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

    /// <summary>
    /// Load a file from storage given a public URL.
    /// Resolves the URL to a disk path, reads the file, and returns its content.
    /// Returns null if the file is not found.
    /// </summary>
    /// <param name="fileUrl">Public URL or relative path to the file.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<FileContent?> LoadFileAsync(string fileUrl, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get the MIME content type for a file extension.
    /// </summary>
    /// <param name="extension">File extension including the dot (e.g., ".pdf").</param>
    /// <returns>MIME type string, defaults to "application/octet-stream".</returns>
    string GetContentType(string extension);

    /// <summary>
    /// Sanitize a filename for safe storage.
    /// Preserves Unicode/Arabic characters, replaces invalid chars with dashes.
    /// </summary>
    /// <param name="fileName">Original filename without extension.</param>
    /// <returns>Sanitized filename safe for file systems.</returns>
    string SanitizeFileName(string fileName);

    /// <summary>
    /// Generate a unique filename with a sanitized original name.
    /// Format: {8-char-hex-prefix}_{sanitized-original-name}.ext
    /// </summary>
    /// <param name="originalFileName">Original filename with extension.</param>
    /// <returns>Unique, filesystem-safe filename.</returns>
    string GenerateUniqueFileName(string originalFileName);
}
