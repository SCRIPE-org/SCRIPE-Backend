using Core.Application.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace Core.Infrastructure.Services;

/// <summary>
/// Image processing service using SkiaSharp.
/// Validates, resizes, converts to WebP, and stores images on disk.
/// </summary>
public sealed class ImageService : IImageService
{
    private readonly IHostEnvironment _env;
    private readonly ILogger<ImageService> _logger;

    private static readonly HashSet<string> AllowedExtensions = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".webp",
        ".gif",
    };

    public ImageService(IHostEnvironment env, ILogger<ImageService> logger)
    {
        _env = env;
        _logger = logger;
    }

    public async Task<string> ProcessAndSaveAsync(
        Stream imageStream,
        string fileName,
        Guid entityId,
        string folder = "avatars",
        int maxDimension = 256,
        long maxSizeBytes = 2 * 1024 * 1024,
        CancellationToken ct = default
    )
    {
        // Validate file extension
        var ext = Path.GetExtension(fileName);
        if (string.IsNullOrEmpty(ext) || !AllowedExtensions.Contains(ext))
        {
            throw new ArgumentException(
                $"Invalid image type '{ext}'. Allowed: {string.Join(", ", AllowedExtensions)}"
            );
        }

        // Validate file size
        if (imageStream.Length > maxSizeBytes)
        {
            throw new ArgumentException(
                $"Image too large ({imageStream.Length / 1024}KB). Maximum: {maxSizeBytes / 1024}KB"
            );
        }

        // Read image with SkiaSharp
        using var inputStream = new SKManagedStream(imageStream);
        using var original = SKBitmap.Decode(inputStream);

        if (original == null)
        {
            throw new ArgumentException("Invalid or corrupted image file");
        }

        // Calculate resize dimensions (cover crop to square, center)
        var size = Math.Min(original.Width, original.Height);
        var cropX = (original.Width - size) / 2;
        var cropY = (original.Height - size) / 2;

        using var cropped = new SKBitmap(maxDimension, maxDimension);
        using var canvas = new SKCanvas(cropped);

        var sourceRect = SKRect.Create(cropX, cropY, size, size);
        var destRect = SKRect.Create(0, 0, maxDimension, maxDimension);

        canvas.DrawBitmap(
            original,
            sourceRect,
            destRect,
            new SKPaint { FilterQuality = SKFilterQuality.High }
        );

        // Encode to WebP
        using var image = SKImage.FromBitmap(cropped);
        using var data = image.Encode(SKEncodedImageFormat.Webp, 85);

        // Determine path
        var uploadsDir = Path.Combine(_env.ContentRootPath, "wwwroot", "uploads", folder);
        Directory.CreateDirectory(uploadsDir);

        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var outputFileName = $"{entityId}.webp";
        var fullPath = Path.Combine(uploadsDir, outputFileName);

        // Delete existing file if present
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        // Write to disk
        await using var fileStream = File.Create(fullPath);
        data.SaveTo(fileStream);

        var relativeUrl = $"/uploads/{folder}/{outputFileName}?v={timestamp}";

        _logger.LogInformation(
            "Processed and saved image for entity {EntityId}: {Path} ({Width}x{Height} → {MaxDim}x{MaxDim})",
            entityId,
            relativeUrl,
            original.Width,
            original.Height,
            maxDimension
        );

        return relativeUrl;
    }

    public Task DeleteAsync(string relativeUrl, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(relativeUrl))
        {
            return Task.CompletedTask;
        }

        // Strip query string (cache buster)
        var urlPath = relativeUrl.Split('?')[0];

        var fullPath = Path.Combine(_env.ContentRootPath, "wwwroot", urlPath.TrimStart('/'));

        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
            _logger.LogInformation("Deleted image at {Path}", fullPath);
        }

        return Task.CompletedTask;
    }
}
