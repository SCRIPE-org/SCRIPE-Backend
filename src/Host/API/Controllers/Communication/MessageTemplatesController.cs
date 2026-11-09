using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Features.MessageTemplates.Commands;
using Core.Application.Features.MessageTemplates.Queries;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// CRUD endpoints for email/SMS/push message templates.
/// Supports Scriban template syntax with conditionals, loops, and filters.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/message-templates")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
[BelongsToModule("Communication")]
public class MessageTemplatesController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ITemplateRenderer _templateRenderer;

    public MessageTemplatesController(ISender mediator, ITemplateRenderer templateRenderer)
    {
        _mediator = mediator;
        _templateRenderer = templateRenderer;
    }

    /// <summary>
    /// Get paginated list of message templates with optional filters
    /// </summary>
    [HttpGet]
    [PermissionRequired("message-templates.view")]
    [ProducesResponseType(typeof(PagedResult<MessageTemplateResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? channel = null,
        [FromQuery] string? language = null,
        [FromQuery] bool? isActive = null
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await _mediator.Send(
            new GetMessageTemplatesQuery(
                page,
                pageSize,
                search,
                channel,
                Language: language,
                IsActive: isActive
            )
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get a single message template by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("message-templates.view")]
    [ProducesResponseType(typeof(MessageTemplateResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id)
    {
        var result = await _mediator.Send(new GetMessageTemplateByIdQuery(id));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new message template
    /// </summary>
    [HttpPost]
    [PermissionRequired("message-templates.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateMessageTemplateCommand command)
    {
        var result = await _mediator.Send(command);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value },
            new { id = result.Value }
        );
    }

    /// <summary>
    /// Update a message template
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("message-templates.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateMessageTemplateCommand command
    )
    {
        // Ensure the ID matches
        var updatedCommand = command with
        {
            Id = id,
        };
        var result = await _mediator.Send(updatedCommand);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a message template
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("message-templates.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id)
    {
        var result = await _mediator.Send(new DeleteMessageTemplateCommand(id));
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Clone a message template
    /// </summary>
    [HttpPost("{id}/clone")]
    [PermissionRequired("message-templates.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Clone(string id, [FromQuery] string? suffix = null)
    {
        var result = await _mediator.Send(new CloneMessageTemplateCommand(id, suffix));
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value },
            new { id = result.Value }
        );
    }

    /// <summary>
    /// Publish a message template (creates immutable version)
    /// </summary>
    [HttpPost("{id}/publish")]
    [PermissionRequired("message-templates.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Publish(string id)
    {
        var result = await _mediator.Send(
            new global::Core.Application.Features.MessageTemplates.Commands.PublishMessageTemplateCommand(
                id
            )
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Archive a message template
    /// </summary>
    [HttpPost("{id}/archive")]
    [PermissionRequired("message-templates.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Archive(string id)
    {
        var result = await _mediator.Send(
            new global::Core.Application.Features.MessageTemplates.Commands.ArchiveMessageTemplateCommand(
                id
            )
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Reset a template's design (colors, radius, font — not Subject/Body) to the current
    /// platform default. For tenant-cloned templates whose design was copied at clone time and
    /// never revisited since; global templates already self-heal on every deploy.
    /// </summary>
    [HttpPost("{id}/reset-design")]
    [PermissionRequired("message-templates.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetDesign(string id)
    {
        var result = await _mediator.Send(
            new global::Core.Application.Features.MessageTemplates.Commands.ResetMessageTemplateDesignCommand(
                id
            )
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Preview a template rendered with sample data using Scriban engine.
    /// Delegates rendering to ITemplateRenderer.RenderRaw (single source of truth).
    /// </summary>
    [HttpPost("preview")]
    [PermissionRequired("message-templates.view")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public IActionResult Preview([FromBody] PreviewTemplateRequest request)
    {
        try
        {
            var rendered = _templateRenderer.RenderRaw(
                request.Subject,
                request.Body,
                request.SampleData
            );

            return Ok(new { subject = rendered.Subject, body = rendered.Body });
        }
        catch (Exception ex)
        {
            return this.BadRequestError($"Template rendering error: {ex.Message}");
        }
    }
}

/// <summary>
/// Request DTO for template preview
/// </summary>
public sealed record PreviewTemplateRequest(
    string? Subject,
    string Body,
    Dictionary<string, object>? SampleData
);
