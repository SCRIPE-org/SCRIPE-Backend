using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Features.MessageTemplates.Commands;
using Core.Application.Features.MessageTemplates.Queries;
using Core.Infrastructure.Architecture;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scriban;
using Scriban.Runtime;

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
[BelongsToModule("Identity")]
public class MessageTemplatesController : ControllerBase
{
    private readonly IMediator _mediator;

    public MessageTemplatesController(IMediator mediator) => _mediator = mediator;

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
        [FromQuery] string? category = null,
        [FromQuery] string? language = null,
        [FromQuery] bool? isActive = null
    )
    {
        var result = await _mediator.Send(
            new GetMessageTemplatesQuery(
                page,
                pageSize,
                search,
                channel,
                category,
                language,
                isActive
            )
        );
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
        var adjustedCommand = command with { Id = id };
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
            return NotFound(new { error = result.Error.Message });

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value },
            new { id = result.Value }
        );
    }

    /// <summary>
    /// Preview a template rendered with sample data using Scriban engine.
    /// Supports conditionals, loops, filters, and nested objects.
    /// </summary>
    [HttpPost("preview")]
    [PermissionRequired("message-templates.view")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public IActionResult Preview([FromBody] PreviewTemplateRequest request)
    {
        try
        {
            var body = RenderScriban(request.Body, request.SampleData);
            var subject =
                request.Subject != null ? RenderScriban(request.Subject, request.SampleData) : null;

            return Ok(new { subject, body });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = $"Template rendering error: {ex.Message}" });
        }
    }

    private static string RenderScriban(string templateText, Dictionary<string, object>? data)
    {
        if (data == null || data.Count == 0)
            return templateText;

        var parsedTemplate = Template.Parse(templateText);

        if (parsedTemplate.HasErrors)
        {
            // Fall back to simple replacement if Scriban can't parse
            var result = templateText;
            foreach (var kvp in data)
            {
                result = result.Replace($"{{{{{kvp.Key}}}}}", kvp.Value?.ToString() ?? "");
            }
            return result;
        }

        var scriptObject = new ScriptObject();
        foreach (var kvp in data)
        {
            scriptObject[kvp.Key] = kvp.Value;
        }

        var context = new TemplateContext();
        context.PushGlobal(scriptObject);

        return parsedTemplate.Render(context);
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
