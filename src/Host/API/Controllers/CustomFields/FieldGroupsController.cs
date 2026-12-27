using System.ComponentModel.DataAnnotations;
using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Field group management endpoints (Wave 5 row 5.2) -- ordered UI groupings of field
/// definitions for one entity type. Same authorization shape as CustomFieldsController:
/// [Authorize] and [OperationalUserOnly] gate the controller, and each action additionally carries
/// its own PermissionRequired attribute (resource "custom-field-groups", one action per
/// endpoint), checked by ASP.NET Core's authorization pipeline against the caller's
/// granted permissions.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/custom-fields/field-groups")]
[BelongsToModule("CustomFields")]
[API.Filters.Resource("custom-field-groups")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class FieldGroupsController : ControllerBase
{
    private readonly ISender _mediator;

    public FieldGroupsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// List field groups for one entity type, ordered for display.
    /// </summary>
    [HttpGet]
    [PermissionRequired("custom-field-groups.view")]
    [ProducesResponseType(typeof(IReadOnlyList<FieldGroupResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFieldGroups(
        [FromQuery] [Required] string entityTypeKey,
        CancellationToken ct = default
    )
    {
        var query = new GetFieldGroupsQuery(entityTypeKey);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new field group.
    /// </summary>
    [HttpPost]
    [PermissionRequired("custom-field-groups.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateFieldGroup(
        [FromBody] CreateFieldGroupRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateFieldGroupCommand(
            request.EntityTypeKey,
            // Wave 6 row 6.5. Positional, matching the command -- and the reason
            // CustomFieldsControllerCommandMappingTests exists is that a mapping like this one
            // previously dropped a parameter silently.
            request.StableKey,
            request.LabelEn,
            request.LabelAr,
            request.SortOrder,
            request.IsGlobal
        );

        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? Created(
                $"/api/v1/custom-fields/field-groups/{result.Value}",
                new { id = result.Value }
            )
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update a field group's display metadata.
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("custom-field-groups.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateFieldGroup(
        string id,
        [FromBody] UpdateFieldGroupRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateFieldGroupCommand(
            id,
            request.LabelEn,
            request.LabelAr,
            request.SortOrder
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a field group (soft delete). Every field in the group is ungrouped, never
    /// blocked and never cascade-deleted -- see DeleteFieldGroupCommandHandler's doc
    /// comment.
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("custom-field-groups.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteFieldGroup(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new DeleteFieldGroupCommand(id), ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Reorder field groups: submit the full set of groups being reassigned a
    /// SortOrder, not a single move -- see ReorderFieldGroupsCommand's doc comment.
    /// </summary>
    [HttpPut("reorder")]
    [PermissionRequired("custom-field-groups.reorder")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ReorderFieldGroups(
        [FromBody] ReorderFieldGroupsRequest request,
        CancellationToken ct = default
    )
    {
        var items = request
            .Items.Select(i => new FieldGroupReorderItem(i.Id, i.SortOrder))
            .ToList();
        var result = await _mediator.Send(new ReorderFieldGroupsCommand(items), ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
