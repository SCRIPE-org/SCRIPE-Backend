using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Features.Email.Commands;
using Core.Application.Features.Email.Queries;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Features.Email.Queries;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Manual email composer endpoints — send emails, search recipients, view sent history.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/emails")]
[Authorize]
[AdminOnly]
[BelongsToModule("Communication")]
public class EmailsController : ControllerBase
{
    private readonly ISender _mediator;

    public EmailsController(ISender mediator) => _mediator = mediator;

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
}
