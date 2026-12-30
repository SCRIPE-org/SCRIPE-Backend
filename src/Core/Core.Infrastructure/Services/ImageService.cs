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

        var profileSettings =
            configuration.GetSection("ProfileImageSettings").Get<FileSettings>()
            ?? configuration.GetSection("UserImageSettings").Get<FileSettings>()
            ?? new FileSettings
            {
                StoragePath = "FileHost/profile-images",
                RequestPath = "/api/files/profile-images",
                AllowedExtensions = ["jpg", "jpeg", "png", "webp", "gif"],
                MaxFileSizeMb = 3,
            };

        // Enforce unified profile-images directory path
        if (
            profileSettings.StoragePath == "FileHost/user-images"
            || string.IsNullOrEmpty(profileSettings.StoragePath)
        )
        {
            profileSettings.StoragePath = "FileHost/profile-images";
        }
        if (
            profileSettings.RequestPath == "/api/files/user-images"
            || string.IsNullOrEmpty(profileSettings.RequestPath)
        )
        {
            profileSettings.RequestPath = "/api/files/profile-images";
        }

        // Load scheme settings from configuration
        _schemeSettings = new Dictionary<string, FileSettings>(StringComparer.OrdinalIgnoreCase)
        {
            ["profile-image"] = profileSettings,
            ["user-image"] = profileSettings,
        };
    }

    public async Task<string> ProcessAndSaveAsync(
        Stream imageStream,
        string fileName,
        string preferredName,
        string scheme = "user-image",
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
        using var sourceImage = SKImage.FromBitmap(original);

        var sourceRect = SKRect.Create(cropX, cropY, size, size);
        var destRect = SKRect.Create(0, 0, maxDimension, maxDimension);

        canvas.DrawImage(
            sourceImage,
            sourceRect,
            destRect,
            new SKSamplingOptions(SKCubicResampler.Mitchell)
        );

        // Encode to WebP
        using var image = SKImage.FromBitmap(cropped);
        using var data = image.Encode(SKEncodedImageFormat.Webp, 85);

        // preferredName can originate from an operational username. Use the file
        // service's basename sanitizer and unique prefix before it reaches the
        // local filesystem/blob key sink.
        var outputFileName = _fileService.GenerateUniqueFileName($"{preferredName}.webp");

        // Route storage through FileService
        using var stream = data.AsStream();
        var savedUrl = await _fileService.SaveFileAsync(
            stream,
            outputFileName,
            scheme,
            outputFileName,
            ct
        );

        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var finalUrl = savedUrl.Contains("?") ? savedUrl : $"{savedUrl}?v={timestamp}";

        _logger.LogInformation(
            "Processed and saved image for {PreferredName}: {Path} ({Width}x{Height} → {MaxDim}x{MaxDim})",
            preferredName,
            finalUrl,
            original.Width,
            original.Height,
            maxDimension
        );

        return finalUrl;
    }

    public async Task DeleteAsync(
        string relativeUrl,
        string scheme = "user-image",
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrEmpty(relativeUrl))
        {
            return;
        }

        // Strip query string (cache buster)
        var urlPath = relativeUrl.Split('?')[0];

        await _fileService.DeleteFileAsync(urlPath, ct);
        _logger.LogInformation("Deleted image at {Path}", urlPath);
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
