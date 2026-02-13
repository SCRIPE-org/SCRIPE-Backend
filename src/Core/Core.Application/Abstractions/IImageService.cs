namespace Core.Application.Abstractions;

/// <summary>
/// Service for processing and storing profile/entity images.
/// Handles validation, resizing, format conversion, and disk storage.
/// </summary>
public interface IImageService
{
    /// <summary>
    /// Process and save a profile image. Returns the relative URL path.
    /// Validates file type and size, resizes to target dimensions, converts to WebP.
    /// </summary>
    /// <param name="imageStream">The raw image stream</param>
    /// <param name="fileName">Original file name (for type validation)</param>
    /// <param name="entityId">Entity ID to use in the stored file name</param>
    /// <param name="folder">Subfolder under uploads (default: "avatars")</param>
    /// <param name="maxDimension">Max width/height in pixels (default: 256)</param>
    /// <param name="maxSizeBytes">Max allowed file size in bytes (default: 2MB)</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>Relative URL path to the stored image</returns>
    Task<string> ProcessAndSaveAsync(
        Stream imageStream,
        string fileName,
        Guid entityId,
        string folder = "avatars",
        int maxDimension = 256,
        long maxSizeBytes = 2 * 1024 * 1024,
        CancellationToken ct = default
    );

    /// <summary>
    /// Delete an image by its relative URL path.
    /// </summary>
    /// <param name="relativeUrl">The relative URL path returned by ProcessAndSaveAsync</param>
    /// <param name="ct">Cancellation token</param>
    Task DeleteAsync(string relativeUrl, CancellationToken ct = default);
}
