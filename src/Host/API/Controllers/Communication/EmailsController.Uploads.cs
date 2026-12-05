using API.Extensions;
using Core.Application.Authorization;
using Core.Application.Features.Email.Commands;
using global::Communication.Application.Commands;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="EmailsController"/> covering inline image and attachment uploads.
/// </summary>
public sealed partial class EmailsController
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

    /// <summary>
    /// Uploads an image for embedding in an email body (maximum 5 MB).
    /// </summary>
    /// <param name="file">The uploaded image file.</param>
    /// <returns>An <see cref="UploadResult"/> containing the public image URL.</returns>
    [HttpPost("upload-image"), EnableRateLimiting("mutation-api")]
    [PermissionRequired("emails.create")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(UploadResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [RequestSizeLimit(MaxImageSize)]
    public async Task<IActionResult> UploadImage(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return this.BadRequestError("No file provided.");

        if (file.Length > MaxImageSize)
            return this.BadRequestError("File exceeds 5 MB limit.");

        var ext = Path.GetExtension(file.FileName);
        if (!AllowedImageExtensions.Contains(ext))
            return this.BadRequestError(
                $"File type '{ext}' is not allowed. Allowed: {string.Join(", ", AllowedImageExtensions)}"
            );

        using var stream = file.OpenReadStream();
        var result = await _mediator.Send(new UploadEmailImageCommand(file.FileName, stream));
        return this.ToIdempotentOkResult(result, url => new UploadResult(url));
    }

    /// <summary>
    /// Uploads a file attachment for an email (maximum 10 MB).
    /// </summary>
    /// <param name="file">The uploaded attachment file.</param>
    /// <returns>An <see cref="AttachmentResult"/> containing attachment metadata.</returns>
    [HttpPost("upload-attachment"), EnableRateLimiting("mutation-api")]
    [PermissionRequired("emails.create")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(AttachmentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [RequestSizeLimit(MaxAttachmentSize)]
    public async Task<IActionResult> UploadAttachment(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return this.BadRequestError("No file provided.");

        if (file.Length > MaxAttachmentSize)
            return this.BadRequestError("File exceeds 10 MB limit.");

        var ext = Path.GetExtension(file.FileName);
        if (!AllowedAttachmentExtensions.Contains(ext))
            return this.BadRequestError(
                $"File type '{ext}' is not allowed. Allowed: {string.Join(", ", AllowedAttachmentExtensions)}"
            );

        using var stream = file.OpenReadStream();
        var result = await _mediator.Send(
            new UploadEmailAttachmentCommand(
                file.FileName,
                file.Length,
                file.ContentType ?? "application/octet-stream",
                stream
            )
        );
        return this.ToIdempotentOkResult(result, val => new AttachmentResult(
            val.FileName,
            val.Size,
            val.Url,
            val.ContentType
        ));
    }
}
