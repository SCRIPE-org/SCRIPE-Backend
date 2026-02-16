using Asp.Versioning;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Simple image and attachment upload endpoints for the email composer.
/// Saves files to FileHost/email-images or FileHost/email-attachments.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/email")]
[Authorize]
[AdminOnly]
[BelongsToModule("Identity")]
public class ImageUploadController : ControllerBase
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
    };

    private static readonly HashSet<string> AllowedAttachmentExtensions = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ".pdf",
        ".doc",
        ".docx",
        ".xls",
        ".xlsx",
        ".png",
        ".jpg",
        ".jpeg",
    };

    private const long MaxImageSize = 5 * 1024 * 1024; // 5 MB
    private const long MaxAttachmentSize = 10 * 1024 * 1024; // 10 MB

    private readonly IWebHostEnvironment _env;

    public ImageUploadController(IWebHostEnvironment env)
    {
        _env = env;
    }

    /// <summary>
    /// Upload an image for use in email body (max 5 MB).
    /// Returns the public URL that can be embedded in HTML.
    /// </summary>
    [HttpPost("upload-image")]
    [PermissionRequired("emails.create")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(UploadResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [RequestSizeLimit(MaxImageSize)]
    public async Task<IActionResult> UploadImage(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { error = "No file provided." });

        if (file.Length > MaxImageSize)
            return BadRequest(new { error = "File exceeds 5 MB limit." });

        var ext = Path.GetExtension(file.FileName);
        if (!AllowedImageExtensions.Contains(ext))
            return BadRequest(
                new
                {
                    error = $"File type '{ext}' is not allowed. Allowed: {string.Join(", ", AllowedImageExtensions)}",
                }
            );

        var result = await SaveFileAsync(file, "email-images", ext);
        return Ok(result);
    }

    /// <summary>
    /// Upload a file attachment for an email (max 10 MB).
    /// Returns attachment metadata (name, size, url, type).
    /// </summary>
    [HttpPost("upload-attachment")]
    [PermissionRequired("emails.create")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(AttachmentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [RequestSizeLimit(MaxAttachmentSize)]
    public async Task<IActionResult> UploadAttachment(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { error = "No file provided." });

        if (file.Length > MaxAttachmentSize)
            return BadRequest(new { error = "File exceeds 10 MB limit." });

        var ext = Path.GetExtension(file.FileName);
        if (!AllowedAttachmentExtensions.Contains(ext))
            return BadRequest(
                new
                {
                    error = $"File type '{ext}' is not allowed. Allowed: {string.Join(", ", AllowedAttachmentExtensions)}",
                }
            );

        var result = await SaveFileAsync(file, "email-attachments", ext);
        return Ok(
            new AttachmentResult(
                file.FileName,
                file.Length,
                result.Url,
                file.ContentType ?? "application/octet-stream"
            )
        );
    }

    // ── Private helpers ──

    private async Task<UploadResult> SaveFileAsync(IFormFile file, string subfolder, string ext)
    {
        var folder = Path.Combine(_env.ContentRootPath, "FileHost", subfolder);
        if (!Directory.Exists(folder))
            Directory.CreateDirectory(folder);

        var fileName = $"{Guid.NewGuid()}{ext}";
        var filePath = Path.Combine(folder, fileName);

        await using var stream = new FileStream(filePath, FileMode.Create);
        await file.CopyToAsync(stream);

        // Build the public URL using the request scheme and host
        var url = $"{Request.Scheme}://{Request.Host}/files/{subfolder}/{fileName}";
        return new UploadResult(url);
    }
}

/// <summary>
/// Result returned after a successful image upload.
/// </summary>
public sealed record UploadResult(string Url);

/// <summary>
/// Result returned after a successful attachment upload.
/// </summary>
public sealed record AttachmentResult(string FileName, long Size, string Url, string ContentType);
