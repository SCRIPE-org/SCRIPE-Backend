using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Features.Email.Commands;
using Core.Application.Features.Email.Queries;
using Core.Infrastructure.Architecture;
using global::Communication.Application.Commands;
using global::Identity.Application.Features.Email.Queries;
using global::Media.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Manual email composer endpoints for sending emails, searching recipients, and viewing sent history.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/emails")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
[BelongsToModule("Communication")]
public sealed partial class EmailsController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of the <see cref="EmailsController"/> class.
    /// </summary>
    /// <param name="mediator">The AstraFlow mediator sender.</param>
    public EmailsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Queues a manual single email for delivery.
    /// </summary>
    /// <param name="command">The manual email send payload.</param>
    /// <returns>The queued email identifier and confirmation message.</returns>
    [HttpPost("send")]
    [PermissionRequired("emails.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SendEmail(
        [FromBody] SendManualEmailCommand command,
        CancellationToken cancellationToken = default
    )
    {
        if (command.Attachments is { Count: > 0 })
        {
            if (command.Attachments.Count > EmailAttachmentPathPolicy.MaxAttachmentsPerEmail)
            {
                return this.BadRequestError(
                    $"Maximum {EmailAttachmentPathPolicy.MaxAttachmentsPerEmail} attachments allowed per email."
                );
            }

            foreach (var rawAttachment in command.Attachments)
            {
                if (
                    !EmailAttachmentPathPolicy.TryNormalizeAttachmentUrl(
                        rawAttachment,
                        out var normalizedUrl,
                        out _
                    )
                )
                {
                    return this.BadRequestError("Invalid email attachment path.");
                }

                var canAccess = await _mediator.Send(
                    new CanAccessFileQuery(normalizedUrl),
                    cancellationToken
                );
                if (!canAccess)
                {
                    return this.BadRequestError("Attachment not found or access denied.");
                }
            }
        }

        var result = await _mediator.Send(command, cancellationToken);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentCreatedResult(
            result,
            string.Empty,
            new { id = result.Value, message = "Email queued for sending." }
        );
    }

    /// <summary>
    /// Queues bulk emails to multiple recipients.
    /// </summary>
    /// <param name="command">The bulk email send payload.</param>
    /// <returns>The queued email identifiers and confirmation message.</returns>
    [HttpPost("send-bulk"), EnableRateLimiting("export-heavy")]
    [PermissionRequired("emails.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SendBulkEmail([FromBody] SendBulkEmailCommand command)
    {
        var result = await _mediator.Send(command);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentCreatedResult(
            result,
            string.Empty,
            new { ids = result.Value, message = $"{result.Value.Count} emails queued for sending." }
        );
    }

    /// <summary>
    /// Searches operators by username for recipient autocomplete suggestions.
    /// </summary>
    /// <param name="search">The search text prefix.</param>
    /// <returns>A list of matching recipient candidates.</returns>
    [HttpGet("search-recipients")]
    [PermissionRequired("emails.view")]
    [ProducesResponseType(typeof(IReadOnlyList<RecipientSearchResult>), StatusCodes.Status200OK)]
    public async Task<IActionResult> SearchRecipients([FromQuery] string search)
    {
        var result = await _mediator.Send(new SearchRecipientsQuery(search));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets a paginated audit history of sent emails with optional filters.
    /// </summary>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The number of items per page, clamped to 1..100.</param>
    /// <param name="search">Optional subject or recipient search filter.</param>
    /// <param name="status">Optional delivery status filter.</param>
    /// <param name="fromDate">Optional UTC start date boundary.</param>
    /// <param name="toDate">Optional UTC end date boundary.</param>
    /// <returns>A paginated list of sent email records.</returns>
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
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await _mediator.Send(
            new GetSentEmailsQuery(page, pageSize, search, status, fromDate, toDate)
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets a single sent email record by encrypted identifier.
    /// </summary>
    /// <param name="id">The encrypted email identifier.</param>
    /// <returns>The sent email details.</returns>
    [HttpGet("{id}")]
    [PermissionRequired("emails.view")]
    [ProducesResponseType(typeof(SentEmailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSentEmailById(string id)
    {
        var result = await _mediator.Send(new GetSentEmailByIdQuery(id));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets aggregated email sending statistics grouped by status and time period.
    /// </summary>
    /// <returns>The email delivery statistics summary.</returns>
    [HttpGet("statistics")]
    [PermissionRequired("emails.view")]
    [ProducesResponseType(typeof(EmailStatisticsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatistics()
    {
        var result = await _mediator.Send(new GetEmailStatisticsQuery());
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Re-queues a previously sent or failed email for delivery.
    /// </summary>
    /// <param name="id">The encrypted email identifier.</param>
    /// <returns>The newly queued email identifier and confirmation message.</returns>
    [HttpPost("{id}/resend")]
    [PermissionRequired("emails.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResendEmail(string id)
    {
        var result = await _mediator.Send(new ResendEmailCommand(id));
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentCreatedResult(
            result,
            string.Empty,
            new { id = result.Value, message = "Email re-queued for sending." }
        );
    }

    /// <summary>
    /// Cancels a pending email (soft-delete).
    /// </summary>
    /// <param name="id">The encrypted email identifier.</param>
    /// <returns>A confirmation message when cancellation succeeds.</returns>
    [HttpDelete("{id}")]
    [PermissionRequired("emails.create")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CancelEmail(string id)
    {
        var result = await _mediator.Send(new CancelEmailCommand(id));
        return this.ToIdempotentOkResult(result, new { message = "Email cancelled successfully." });
    }
}
