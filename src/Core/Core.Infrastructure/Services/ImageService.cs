using Core.Application.Abstractions;
using Core.Infrastructure.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace Core.Infrastructure.Services;

/// <summary>
/// Image processing service using SkiaSharp.
/// Validates, resizes, converts to WebP, and stores images via FileHost.
/// No wwwroot dependency — uses FileSettings-based storage paths.
/// </summary>
public sealed class ImageService : IImageService
{
    private readonly ILogger<ImageService> _logger;
    private readonly IFileService _fileService;
    private readonly Dictionary<string, FileSettings> _schemeSettings;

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

    public ImageService(
        ILogger<ImageService> logger,
        IFileService fileService,
        IConfiguration configuration
    )
    {
        _logger = logger;
        _fileService = fileService;

        // Load scheme settings from configuration
        _schemeSettings = new Dictionary<string, FileSettings>
        {
            ["admin-image"] =
                configuration.GetSection("AdminImageSettings").Get<FileSettings>()
                ?? new FileSettings
                {
                    StoragePath = "FileHost/admins-images",
                    RequestPath = "/api/files/admin-images",
                    AllowedExtensions = ["jpg", "jpeg", "png", "webp", "gif"],
                    MaxFileSizeMb = 3,
                },
        };
    }

    [Obsolete]
    public async Task<string> ProcessAndSaveAsync(
        Stream imageStream,
        string fileName,
        string preferredName,
        string scheme = "admin-image",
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

        // Get settings for the scheme
        var settings = GetSettings(scheme);

        // Output filename: {preferredName}.webp
        var outputFileName = $"{preferredName}.webp";

        // Build absolute path using FileHost storage path
        var absoluteDir = _fileService.GetAbsolutePath(settings.StoragePath!);
        Directory.CreateDirectory(absoluteDir);

        var fullPath = Path.Combine(absoluteDir, outputFileName);

        // Delete existing file if present (replace on re-upload)
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        // Write to disk
        await using var fileStream = File.Create(fullPath);
        data.SaveTo(fileStream);

        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var relativeUrl = $"{settings.RequestPath}/{outputFileName}?v={timestamp}";

        _logger.LogInformation(
            "Processed and saved image for {PreferredName}: {Path} ({Width}x{Height} → {MaxDim}x{MaxDim})",
            preferredName,
            relativeUrl,
            original.Width,
            original.Height,
            maxDimension
        );

        return relativeUrl;
    }

    public Task DeleteAsync(
        string relativeUrl,
        string scheme = "admin-image",
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrEmpty(relativeUrl))
        {
            return Task.CompletedTask;
        }

        var settings = GetSettings(scheme);

        // Strip query string (cache buster)
        var urlPath = relativeUrl.Split('?')[0];

        // Extract filename from URL path (e.g. "/api/files/admin-images/username.webp" → "username.webp")
        var fileName = Path.GetFileName(urlPath);
        var absoluteDir = _fileService.GetAbsolutePath(settings.StoragePath!);
        var fullPath = Path.Combine(absoluteDir, fileName);

        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
            _logger.LogInformation("Deleted image at {Path}", fullPath);
        }

        return Task.CompletedTask;
    }

    private FileSettings GetSettings(string scheme)
    {
        if (_schemeSettings.TryGetValue(scheme.ToLowerInvariant(), out var settings))
        {
            return settings;
        }

        throw new InvalidOperationException(
            $"Unknown image scheme '{scheme}'. Allowed: {string.Join(", ", _schemeSettings.Keys)}"
        );
    }
}
