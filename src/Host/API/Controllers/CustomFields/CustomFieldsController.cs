using API.Extensions;
using Asp.Versioning;
using Core.Application.Common;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// CustomField management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/custom-fields")]
[BelongsToModule("CustomFields")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class CustomFieldsController : ControllerBase
{
    private readonly ISender _mediator;

    public CustomFieldsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get all registered entity types in the system
    /// </summary>
    [HttpGet("entity-types")]
    [PermissionRequired("custom-fields.view")]
    [ProducesResponseType(typeof(IReadOnlyList<EntityTypeResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEntityTypes(CancellationToken ct = default)
    {
        var query = new GetEntityTypesQuery();
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get paginated list of customFields
    /// </summary>
    [HttpGet]
    [PermissionRequired("custom-fields.view")]
    [ProducesResponseType(typeof(PagedResult<CustomFieldListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCustomFields(
                [FromQuery] int page = 1,
                [FromQuery] int pageSize = 20,
                [FromQuery] string? search = null,
                [FromQuery] string? entityTypeKey = null,
                CancellationToken ct = default)
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetCustomFieldsQuery(page, pageSize, search, entityTypeKey);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get customField by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("custom-fields.view")]
    [ProducesResponseType(typeof(CustomFieldResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCustomField(string id, CancellationToken ct = default)
    {
        var query = new GetCustomFieldByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new customField
    /// </summary>
    [HttpPost]
    [PermissionRequired("custom-fields.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateCustomField(
          [FromBody] CreateCustomFieldRequest request,
          CancellationToken ct = default)
    {
        var command = new CreateCustomFieldCommand(
        request.EntityTypeKey,
        request.Key,
        request.LabelEn,
        request.LabelAr,
        request.PlaceholderEn,
        request.PlaceholderAr,
        request.ValueType,
        request.IsRequired,
        request.Options,
        request.SortOrder,
        request.IsGlobal,
        request.ValidatorKind,
        request.ValidatorParam,
        request.FieldGroupId
        );

        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? Created($"/api/v1/custom-fields/{result.Value}", new { id = result.Value })
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update a customField
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("custom-fields.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateCustomField(
          string id,
          [FromBody] UpdateCustomFieldRequest request,
          CancellationToken ct = default)
    {
        var command = new UpdateCustomFieldCommand(
        id,
        request.LabelEn,
        request.LabelAr,
        request.PlaceholderEn,
        request.PlaceholderAr,
        request.IsRequired,
        request.Options,
        request.SortOrder,
        request.IsActive ?? true,
        request.ValidatorKind,
        request.ValidatorParam,
        request.FieldGroupId
        );

        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a customField (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("custom-fields.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DeleteCustomField(string id, CancellationToken ct =
          default)
    {
        var command = new DeleteCustomFieldCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// The change history of one custom field: who created, edited, deactivated, deleted or restored
    /// the definition, its versions, its options and its visibility rules (Wave 6 row 6.6).
    ///
    /// <para>
    /// A soft-deleted field still answers here — "who deleted this?" is the question this endpoint
    /// most exists for, so unlike every other route on this controller a deleted definition is not a
    /// 404.
    /// </para>
    ///
    /// <para>
    /// Values are never included. The history covers definitions only; a custom field's stored
    /// values are read through the values endpoints, under their own field-restriction and
    /// visibility-rule checks.
    /// </para>
    ///
    /// <para>
    /// Returns 403 for a platform-owned field unless the caller is a platform Super Admin, and 500
    /// with <c>SYSTEM_MODULE_DEPENDENCY_UNAVAILABLE</c> when this service is deployed without the
    /// module that hosts the audit store — in which case no history was captured either.
    /// </para>
    /// </summary>
    [HttpGet("{id}/history")]
    [PermissionRequired("custom-fields.view-history")]
    [ProducesResponseType(typeof(FieldHistoryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCustomFieldHistory(
        string id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetFieldHistoryQuery(id, page, pageSize), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
