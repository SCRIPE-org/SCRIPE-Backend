
using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Features.Email.Commands;
using Core.Application.Features.Email.Queries;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Features.Email.Queries;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Manual email composer endpoints — send emails, search recipients, view sent history.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/emails")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
[BelongsToModule("Communication")]
public class EmailsController : ControllerBase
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

    private readonly ISender _mediator;
    private readonly IFileService _fileService;

    public EmailsController(ISender mediator, IFileService fileService)
    {
        _mediator = mediator;
        _fileService = fileService;
    }

    /// <summary>
    /// Send a manual email
    /// </summary>
    [HttpPost("send")]
    [PermissionRequired("emails.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SendEmail([FromBody] SendManualEmailCommand command)
    {
        var result = await _mediator.Send(command);
        if (!result.IsSuccess)
            return BadRequest(new { error = result.Error.Message });

        return Created("", new { id = result.Value, message = "Email queued for sending." });
    }

    /// <summary>
    /// Send bulk emails to multiple recipients
    /// </summary>
    [HttpPost("send-bulk")]
    [PermissionRequired("emails.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SendBulkEmail([FromBody] SendBulkEmailCommand command)
    {
        var result = await _mediator.Send(command);
        if (!result.IsSuccess)
            return BadRequest(new { error = result.Error.Message });

        return Created(
            "",
            new { ids = result.Value, message = $"{result.Value.Count} emails queued for sending." }
        );
    }

    /// <summary>
    /// Search admins/users for the autocomplete dropdown
    /// </summary>
    [HttpGet("search-recipients")]
    [PermissionRequired("emails.view")]
    [ProducesResponseType(typeof(IReadOnlyList<RecipientSearchResult>), StatusCodes.Status200OK)]
    public async Task<IActionResult> SearchRecipients([FromQuery] string search)
    {
        var result = await _mediator.Send(new SearchRecipientsQuery(search));
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get paginated list of sent emails (audit history)
    /// </summary>
    [HttpGet("sent")]
    [PermissionRequired("emails.view")]
    [ProducesResponseType(typeof(PagedResult<SentEmailResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSentEmails(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await _mediator.Send(
            new GetSentEmailsQuery(page, pageSize, search, status, fromDate, toDate)
        );
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get a single sent email by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("emails.view")]
    [ProducesResponseType(typeof(SentEmailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSentEmailById(string id)
    {
        var result = await _mediator.Send(new GetSentEmailByIdQuery(id));
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get email sending statistics — totals by status + time-based counts
    /// </summary>
    [HttpGet("statistics")]
    [PermissionRequired("emails.view")]
    [ProducesResponseType(typeof(EmailStatisticsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatistics()
    {
        var result = await _mediator.Send(new GetEmailStatisticsQuery());
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Resend a previously sent or failed email
    /// </summary>
    [HttpPost("{id}/resend")]
    [PermissionRequired("emails.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResendEmail(string id)
    {
        var result = await _mediator.Send(new ResendEmailCommand(id));

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Created("", new { id = result.Value, message = "Email re-queued for sending." });
    }

    /// <summary>
    /// Cancel a pending email (soft-delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("emails.create")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CancelEmail(string id)
    {
        var result = await _mediator.Send(new CancelEmailCommand(id));

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Ok(new { message = "Email cancelled successfully." });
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

        using var stream = file.OpenReadStream();
        var uniqueFileName = _fileService.GenerateUniqueFileName(file.FileName);
        var url = await _fileService.SaveFileAsync(
            stream,
            file.FileName,
            "email-images",
            uniqueFileName
        );

        return Ok(new UploadResult(url));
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

        using var stream = file.OpenReadStream();
        var uniqueFileName = _fileService.GenerateUniqueFileName(file.FileName);
        var url = await _fileService.SaveFileAsync(
            stream,
            file.FileName,
            "email-attachments",
            uniqueFileName
        );

        return Ok(
            new AttachmentResult(
                file.FileName,
                file.Length,
                url,
                file.ContentType ?? "application/octet-stream"
            )
        );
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
