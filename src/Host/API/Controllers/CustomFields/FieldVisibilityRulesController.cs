using System.ComponentModel.DataAnnotations;
using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Visibility-rule management endpoints (Wave 5 row 5.3) — data-driven rules that hide a custom field
/// on records where it does not apply.
///
/// A FLAT SIBLING CONTROLLER, NOT NESTED UNDER THE FIELD
/// ---------------------------------------------------
/// A rule always belongs to exactly one field, so <c>custom-fields/{id}/visibility-rules</c> would read
/// more naturally. The flat shape is chosen anyway because it is the module's only precedent
/// (FieldGroupsController), and because a nested route reopens the literal-versus-parameter route
/// precedence problem row 5.2 already had to solve. The owning field arrives as a parameter instead, and
/// the handlers enforce the relationship.
///
/// THESE RULES ARE PRESENTATION, NOT SECURITY
/// -----------------------------------------
/// Its own permission resource, deliberately separate from <c>custom-fields</c>: useristering which
/// fields apply to which records is a different job from defining the fields themselves. It is also NOT
/// the resource that governs who may SEE a field — that is field-level security on the role or group,
/// and the create endpoint refuses role-shaped rules with a message saying so.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/custom-fields/visibility-rules")]
[BelongsToModule("CustomFields")]
[API.Filters.Resource("custom-field-visibility-rules")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class FieldVisibilityRulesController : ControllerBase
{
    private readonly ISender _mediator;

    public FieldVisibilityRulesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// List the visibility rules configured on one custom field.
    /// </summary>
    /// <remarks>
    /// <c>[Required]</c> on the query parameter is not decoration: row 5.2's fix round found that an
    /// omitted key returned an empty 200, which reads as "this field has no rules" for a request that
    /// never named a field.
    /// </remarks>
    [HttpGet]
    [PermissionRequired("custom-field-visibility-rules.view")]
    [ProducesResponseType(
        typeof(IReadOnlyList<FieldVisibilityRuleUserResponse>),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRules(
        [FromQuery] [Required] string customFieldId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetFieldVisibilityRulesQuery(customFieldId), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a visibility rule on one custom field.
    /// </summary>
    [HttpPost]
    [PermissionRequired("custom-field-visibility-rules.create")]
    [ProducesResponseType(typeof(string), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateRule(
        [FromBody] CreateFieldVisibilityRuleRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateFieldVisibilityRuleCommand(
            request.CustomFieldId,
            request.ExpressionJson,
            request.Priority
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? Created(
                $"/api/v1/custom-fields/visibility-rules?customFieldId={request.CustomFieldId}",
                result.Value
            )
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update a rule's expression or priority. The field it belongs to is immutable.
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("custom-field-visibility-rules.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateRule(
        // string, never Guid: ids are encrypted on the wire throughout this module, and the handler
        // decrypts. A Guid parameter here would reject every real id.
        string id,
        [FromBody] UpdateFieldVisibilityRuleRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateFieldVisibilityRuleCommand(
            id,
            request.ExpressionJson,
            request.Priority
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a visibility rule. The field becomes unconditionally visible if it was its last rule.
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("custom-field-visibility-rules.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteRule(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new DeleteFieldVisibilityRuleCommand(id), ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
