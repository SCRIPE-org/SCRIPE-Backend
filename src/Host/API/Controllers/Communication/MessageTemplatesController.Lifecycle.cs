using API.Extensions;
using Core.Application.Authorization;
using Core.Application.Emails;
using Core.Application.Features.Html;
using Core.Application.Features.MessageTemplates.Commands;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="MessageTemplatesController"/> covering template cloning and deletion.
/// </summary>
public sealed partial class MessageTemplatesController
{
    /// <summary>
    /// Clones an existing message template with an optional name suffix.
    /// </summary>
    /// <param name="id">The encrypted source template identifier.</param>
    /// <param name="suffix">Optional suffix appended to the cloned template name.</param>
    /// <returns>An object containing the encrypted identifier of the cloned template.</returns>
    [HttpPost("{id}/clone")]
    [PermissionRequired("message-templates.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Clone(string id, [FromQuery] string? suffix = null)
    {
        var result = await _mediator.Send(new CloneMessageTemplateCommand(id, suffix));
        return this.ToIdempotentCreatedAtActionResult(
            result,
            nameof(GetById),
            clonedId => new { id = clonedId },
            clonedId => new { id = clonedId }
        );
    }

    /// <summary>
    /// Publishes a message template, creating an immutable published snapshot.
    /// </summary>
    /// <param name="id">The encrypted template identifier.</param>
    /// <returns>No content when publication succeeds.</returns>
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
    /// Archives a message template.
    /// </summary>
    /// <param name="id">The encrypted template identifier.</param>
    /// <returns>No content when archiving succeeds.</returns>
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
    /// Resets a template's design tokens (colors, radius, font) to the current platform default without altering content.
    /// </summary>
    /// <param name="id">The encrypted template identifier.</param>
    /// <returns>No content when the design reset succeeds.</returns>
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
    /// Renders a Scriban message template preview using sample variables.
    /// </summary>
    /// <param name="request">The subject, Scriban body, and sample data payload.</param>
    /// <returns>The rendered subject and body HTML or text.</returns>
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

            var sanitizedSubject =
                rendered.Subject != null ? EmailHeaderSanitizer.Sanitize(rendered.Subject) : null;
            var sanitizedBody = HtmlAllowlistSanitizer.SanitizeEmail(rendered.Body);

            return Ok(new { subject = sanitizedSubject, body = sanitizedBody });
        }
        catch (Exception)
        {
            return this.BadRequestError(
                "Template rendering failed. Verify template syntax and sample variables."
            );
        }
    }
}
