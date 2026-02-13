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
    /// <param name="preferredName">Preferred output file name (without extension), e.g. username</param>
    /// <param name="scheme">File storage scheme (e.g. "admin-image")</param>
    /// <param name="maxDimension">Max width/height in pixels (default: 256)</param>
    /// <param name="maxSizeBytes">Max allowed file size in bytes (default: 2MB)</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>Relative URL path to the stored image</returns>
    Task<string> ProcessAndSaveAsync(
        Stream imageStream,
        string fileName,
        string preferredName,
        string scheme = "admin-image",
        int maxDimension = 256,
        long maxSizeBytes = 2 * 1024 * 1024,
        CancellationToken ct = default
    );

    /// <summary>
    /// Delete an image by its relative URL path.
    /// </summary>
    /// <param name="relativeUrl">The relative URL path returned by ProcessAndSaveAsync</param>
    /// <param name="scheme">File storage scheme (e.g. "admin-image")</param>
    /// <param name="ct">Cancellation token</param>
    Task DeleteAsync(
        string relativeUrl,
        string scheme = "admin-image",
        CancellationToken ct = default
    );
}
