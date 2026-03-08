using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Generic file upload endpoints.
/// Provides a reusable image upload endpoint used by multiple features
/// (identity provider icons, OAuth app logos, etc.).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/uploads")]
[Authorize]
[AdminOnly]
[BelongsToModule("Media")]
public class UploadController : ControllerBase
{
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

    private const long MaxImageSize = 2 * 1024 * 1024; // 2 MB

    private readonly IFileService _fileService;

    public UploadController(IFileService fileService)
    {
        _fileService = fileService;
    }

    /// <summary>
    /// Upload an image for general use (logos, icons, branding).
    /// Max file size: 2 MB. Allowed types: PNG, JPG, JPEG, GIF, SVG, WebP, ICO.
    /// Returns the relative URL that can be stored in entity fields.
    /// </summary>
    [HttpPost("image")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(ImageUploadResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [RequestSizeLimit(MaxImageSize)]
    public async Task<IActionResult> UploadImage(IFormFile file)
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

        return Ok(new ImageUploadResult(url));
    }
}

/// <summary>
/// Result returned after a successful image upload via the generic upload endpoint.
/// </summary>
public sealed record ImageUploadResult(string Url);
