using System.ComponentModel.DataAnnotations;

namespace Core.Infrastructure.Settings;

/// <summary>
/// File storage configuration settings.
/// </summary>
public sealed class FileSettings
{
    /// <summary>
    /// Relative path to store files (from content root).
    /// </summary>
    public string? StoragePath { get; set; }

    /// <summary>
    /// Request path prefix for serving files (e.g., /api/files/images).
    /// </summary>
    public string? RequestPath { get; set; }

    /// <summary>
    /// Allowed file extensions (without dot).
    /// </summary>
    public string[]? AllowedExtensions { get; set; }

    /// <summary>
    /// Maximum file size in megabytes.
    /// </summary>
    public long MaxFileSizeMb { get; set; } = 10;

    /// <summary>
    /// Maximum file size in bytes (computed).
    /// </summary>
    public long MaxFileSizeBytes => MaxFileSizeMb * 1024 * 1024;
}
