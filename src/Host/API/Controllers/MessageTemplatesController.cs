using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Features.MessageTemplates.Commands;
using Core.Application.Features.MessageTemplates.Queries;
using Core.Infrastructure.Architecture;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// CRUD endpoints for email/SMS message templates.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/message-templates")]
[Authorize]
[AdminOnly]
[BelongsToModule("Identity")]
public class MessageTemplatesController : ControllerBase
{
    private readonly IMediator _mediator;

    public MessageTemplatesController(IMediator mediator) => _mediator = mediator;

    /// <summary>
    /// Get paginated list of message templates
    /// </summary>
    [HttpGet]
    [PermissionRequired("message-templates.view")]
    [ProducesResponseType(typeof(PagedResult<MessageTemplateResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null
    )
    {
        var result = await _mediator.Send(new GetMessageTemplatesQuery(page, pageSize, search));
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get template by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("message-templates.view")]
    [ProducesResponseType(typeof(MessageTemplateResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id)
    {
        var result = await _mediator.Send(new GetMessageTemplateByIdQuery(id));
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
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
            return BadRequest(new { error = result.Error.Message });

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value },
            new { id = result.Value }
        );
    }

    /// <summary>
    /// Update an existing message template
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
        // Ensure the ID from route matches the command
        var adjustedCommand = command with
        {
            Id = id,
        };
        var result = await _mediator.Send(adjustedCommand);
        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Delete a message template (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("message-templates.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id)
    {
        var result = await _mediator.Send(new DeleteMessageTemplateCommand(id));
        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Preview a template rendered with sample data
    /// </summary>
    [HttpPost("preview")]
    [PermissionRequired("message-templates.view")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public IActionResult Preview([FromBody] PreviewTemplateRequest request)
    {
        // Simple preview: replace {{placeholders}} with provided data
        var body = request.Body;
        var subject = request.Subject;

        if (request.SampleData != null)
        {
            foreach (var kvp in request.SampleData)
            {
                body = body.Replace($"{{{{{kvp.Key}}}}}", kvp.Value);
                if (subject != null)
                    subject = subject.Replace($"{{{{{kvp.Key}}}}}", kvp.Value);
            }
        }

        return Ok(new { subject, body });
    }
}

/// <summary>
/// Request DTO for template preview
/// </summary>
public sealed record PreviewTemplateRequest(
    string? Subject,
    string Body,
    Dictionary<string, string>? SampleData
);
