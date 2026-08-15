using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.DTOs;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Consolidated file upload endpoints.
/// Supports both single-request image/video uploads (AdminOnly)
/// and multi-part chunked file uploads (session-based).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/uploads")]
[Authorize]
[BelongsToModule("Media")]
public class UploadsController : ControllerBase
{
    private readonly IUploadService _uploadService;
    private readonly IFileService _fileService;
    private readonly IMediaFileRegistrar _mediaFileRegistrar;
    private readonly ICurrentUser _currentUser;

    private static readonly HashSet<string> AllowedImageExtensions = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ".png",
        ".jpg",
        ".jpeg",
        ".gif",
        ".svg",
        ".webp",
        ".ico",
    };

    private static readonly HashSet<string> AllowedVideoExtensions = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ".mp4",
        ".webm",
        ".ogg",
        ".mov",
    };

    private const long MaxImageSize = 2 * 1024 * 1024; // 2 MB
    private const long MaxVideoSize = 50 * 1024 * 1024; // 50 MB

    public UploadsController(
        IUploadService uploadService,
        IFileService fileService,
        IMediaFileRegistrar mediaFileRegistrar,
        ICurrentUser currentUser)
    {
        _uploadService = uploadService;
        _fileService = fileService;
        _mediaFileRegistrar = mediaFileRegistrar;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Upload an image for general use (logos, icons, branding).
    /// Max file size: 2 MB. Allowed types: PNG, JPG, JPEG, GIF, SVG, WebP, ICO.
    /// Returns the public URL that can be stored in entity fields.
    /// </summary>
    [HttpPost("image")]
    [AdminOnly]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(MediaUploadResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [RequestSizeLimit(MaxImageSize)]
    public async Task<IActionResult> UploadImage(IFormFile file, CancellationToken ct)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { error = "No file provided." });

        if (file.Length > MaxImageSize)
            return BadRequest(new { error = "File exceeds 2 MB limit." });

        var ext = Path.GetExtension(file.FileName);
        if (!AllowedImageExtensions.Contains(ext))
            return BadRequest(
                new
                {
                    error = $"File type '{ext}' is not allowed. Allowed: {string.Join(", ", AllowedImageExtensions)}",
                }
            );

        using var stream = file.OpenReadStream();
        var uniqueFileName = _fileService.GenerateUniqueFileName(file.FileName);
        var url = await _fileService.SaveFileAsync(stream, file.FileName, "image", uniqueFileName);

        // Makes the upload discoverable via CanAccessFileQuery/DownloadsController.
        // No tenant context (a system/global admin with no drill-down) means this
        // is genuinely tenant-global — e.g. a system-wide default logo — never a
        // guess at a specific tenant's ownership.
        await _mediaFileRegistrar.RegisterAsync(
            new MediaFileRegistration(
                Name: Path.GetFileNameWithoutExtension(file.FileName),
                FileName: uniqueFileName,
                ContentType: file.ContentType,
                Size: file.Length,
                StoragePath: url,
                PublicUrl: url,
                TenantId: _currentUser.EffectiveTenantId),
            ct);

        return Ok(new MediaUploadResult(url));
    }

    /// <summary>
    /// Upload a video for general use (builder backgrounds, hero videos).
    /// Max file size: 50 MB. Allowed types: MP4, WebM, OGG, MOV.
    /// Returns the relative URL that can be stored in entity fields.
    /// </summary>
    [HttpPost("video")]
    [AdminOnly]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(MediaUploadResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [RequestSizeLimit(MaxVideoSize)]
    public async Task<IActionResult> UploadVideo(IFormFile file, CancellationToken ct)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { error = "No file provided." });

        if (file.Length > MaxVideoSize)
            return BadRequest(new { error = "File exceeds 50 MB limit." });

        var ext = Path.GetExtension(file.FileName);
        if (!AllowedVideoExtensions.Contains(ext))
            return BadRequest(
                new
                {
                    error = $"File type '{ext}' is not allowed. Allowed: {string.Join(", ", AllowedVideoExtensions)}",
                }
            );

        using var stream = file.OpenReadStream();
        var uniqueFileName = _fileService.GenerateUniqueFileName(file.FileName);
        var url = await _fileService.SaveFileAsync(stream, file.FileName, "video", uniqueFileName);

        // See UploadImage — makes the upload discoverable via CanAccessFileQuery.
        await _mediaFileRegistrar.RegisterAsync(
            new MediaFileRegistration(
                Name: Path.GetFileNameWithoutExtension(file.FileName),
                FileName: uniqueFileName,
                ContentType: file.ContentType,
                Size: file.Length,
                StoragePath: url,
                PublicUrl: url,
                TenantId: _currentUser.EffectiveTenantId),
            ct);

        return Ok(new MediaUploadResult(url));
    }

    /// <summary>
    /// Initialize a new file upload session
    /// </summary>
    [HttpPost("init")]
    public async Task<IActionResult> InitializeUpload([FromBody] InitUploadRequest request)
    {
        // Scheme determines file category (image, video, document, etc.)
        // If not provided, default to "document"
        var category = string.IsNullOrEmpty(request.Scheme) ? "document" : request.Scheme;

        var uploadId = await _uploadService.InitializeUploadAsync(
            request.FileName,
            request.FileSize,
            category
        );

        return Ok(new { uploadId });
    }

    /// <summary>
    /// Upload a file chunk
    /// </summary>
    [HttpPost("{uploadId}/chunk")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadChunk(
        string uploadId,
        [FromForm] UploadChunkRequest request
    )
    {
        if (request.Chunk == null || request.Chunk.Length == 0)
            return BadRequest("Invalid chunk");

        using var stream = request.Chunk.OpenReadStream();
        await _uploadService.UploadChunkAsync(uploadId, stream, request.Offset);

        return Ok();
    }

    /// <summary>
    /// Get upload status
    /// </summary>
    [HttpGet("{uploadId}")]
    public async Task<IActionResult> GetStatus(string uploadId)
    {
        var status = await _uploadService.GetUploadStatusAsync(uploadId);
        if (status == null)
            return NotFound();

        return Ok(status);
    }
}

public record InitUploadRequest(string FileName, long FileSize, string? Scheme = "document");

public record UploadChunkRequest(IFormFile Chunk, long Offset);

/// <summary>
/// Result returned after a successful media upload (image or video).
/// </summary>
public sealed record MediaUploadResult(string Url);
