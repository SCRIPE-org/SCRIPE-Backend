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
/// CRUD and lifecycle endpoints for Scriban-based email, SMS, and push message templates.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/message-templates")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
[BelongsToModule("Communication")]
public sealed partial class MessageTemplatesController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ITemplateRenderer _templateRenderer;

    /// <summary>
    /// Initializes a new instance of the <see cref="MessageTemplatesController"/> class.
    /// </summary>
    /// <param name="mediator">The AstraFlow mediator sender.</param>
    /// <param name="templateRenderer">The Scriban template rendering service.</param>
    public MessageTemplatesController(ISender mediator, ITemplateRenderer templateRenderer)
    {
        _mediator = mediator;
        _templateRenderer = templateRenderer;
    }

    /// <summary>
    /// Gets a paginated list of message templates with optional channel, language, and status filters.
    /// </summary>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The number of templates per page, clamped to 1..100.</param>
    /// <param name="search">Optional search term.</param>
    /// <param name="channel">Optional delivery channel filter.</param>
    /// <param name="language">Optional language code filter.</param>
    /// <param name="isActive">Optional active status filter.</param>
    /// <returns>A paginated list of message templates.</returns>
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
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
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
    /// Gets a single message template by encrypted identifier.
    /// </summary>
    /// <param name="id">The encrypted template identifier.</param>
    /// <returns>The message template details.</returns>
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
    /// Creates a new message template.
    /// </summary>
    /// <param name="command">The message template creation command payload.</param>
    /// <returns>An object containing the encrypted identifier of the created template.</returns>
    [HttpPost]
    [PermissionRequired("message-templates.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateMessageTemplateCommand command)
    {
        var result = await _mediator.Send(command);
        return this.ToIdempotentCreatedAtActionResult(
            result,
            nameof(GetById),
            id => new { id },
            id => new { id }
        );
    }

    /// <summary>
    /// Updates an existing message template.
    /// </summary>
    /// <param name="id">The encrypted template identifier from the route.</param>
    /// <param name="request">The message template update request body payload (omits route <c>id</c>).</param>
    /// <returns>No content when the template is updated.</returns>
    [HttpPut("{id}")]
    [PermissionRequired("message-templates.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateMessageTemplateRequest request
    )
    {
        var updatedCommand = new UpdateMessageTemplateCommand(
            Id: id,
            Subject: request.Subject,
            Body: request.Body,
            IsActive: request.IsActive,
            Description: request.Description,
            PlaceholderSchema: request.PlaceholderSchema,
            DesignVariables: request.DesignVariables,
            Category: request.Category,
            Tags: request.Tags
        )
        {
            RowVersion = request.RowVersion,
        };
        var result = await _mediator.Send(updatedCommand);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Soft-deletes a message template by encrypted identifier.
    /// </summary>
    /// <param name="id">The encrypted template identifier.</param>
    /// <returns>No content when the template is deleted.</returns>
    [HttpDelete("{id}")]
    [PermissionRequired("message-templates.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id)
    {
        var result = await _mediator.Send(new DeleteMessageTemplateCommand(id));
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
