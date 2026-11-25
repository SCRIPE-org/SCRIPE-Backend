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
/// Reads and writes a specific record's custom-field values. Unlike
/// CustomFieldsController (definitions, admin-only permission), these endpoints
/// authorize against the OWNER entity type's own permission resource -- resolved
/// per-request from IEntityTypeRegistry, since the permission string depends on
/// the entityTypeKey route parameter and can't be a static [PermissionRequired]
/// attribute. [AdminOnly] is the coarse gate (matches every sibling CRUD
/// controller); the handler enforces the specific resource permission.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/custom-fields/values")]
[BelongsToModule("CustomFields")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class CustomFieldValuesController : ControllerBase
{
    private readonly ISender _mediator;

    public CustomFieldValuesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Active definitions for an entity type, values unset -- the create-form shape.
    /// </summary>
    [HttpGet("{entityTypeKey}")]
    [ProducesResponseType(
        typeof(IReadOnlyList<EntityCustomFieldValueResponse>),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetDefinitions(
        string entityTypeKey,
        CancellationToken ct = default
    )
    {
        var query = new GetEntityCustomFieldValuesQuery(entityTypeKey, null);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Active definitions merged with one owner record's stored values -- the edit-form shape.
    /// </summary>
    [HttpGet("{entityTypeKey}/{ownerId}")]
    [ProducesResponseType(
        typeof(IReadOnlyList<EntityCustomFieldValueResponse>),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetValues(
        string entityTypeKey,
        string ownerId,
        CancellationToken ct = default
    )
    {
        var query = new GetEntityCustomFieldValuesQuery(entityTypeKey, ownerId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Active definitions (as column headers) plus every requested owner's
    /// stored values, in one round trip -- backs a table's dynamic
    /// custom-field columns for a page of rows. POST because the id list can
    /// exceed a comfortable query-string length, not because this mutates
    /// anything.
    /// </summary>
    [HttpPost("{entityTypeKey}/bulk"), EnableRateLimiting("mutation-api")]
    [ProducesResponseType(typeof(BulkEntityCustomFieldValuesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetBulkValues(
        string entityTypeKey,
        [FromBody] BulkOwnerIdsRequest request,
        CancellationToken ct = default
    )
    {
        var query = new GetBulkEntityCustomFieldValuesQuery(entityTypeKey, request.OwnerIds ?? []);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Exports every accessible owner record's stored custom-field values for one entity type as an
    /// XLSX workbook (Wave 6 row 6.4's completion) — the data-shaped sibling of
    /// CustomFieldsController's definitions export.
    ///
    /// <para>
    /// Which owner records may be named comes from the same scoped, tenant-filtered enumeration a
    /// picker for this entity type would use, not from anything the caller supplies — there is no
    /// owner-id list to pass in. Fields the caller is restricted from seeing are omitted from every
    /// row, applied in the handler for the same reason the definitions export does it: no file
    /// response in this product gets field-level security from the response-projection middleware.
    /// </para>
    /// </summary>
    [HttpGet("{entityTypeKey}/export"), EnableRateLimiting("export-heavy")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ExportValues(
        string entityTypeKey,
        CancellationToken ct = default
    )
    {
        HttpContext.Items[Core.Application.DataExchange.FieldLevelSecurityKeys.SelfEnforced] = true;
        var result = await _mediator.Send(new ExportCustomFieldValuesQuery(entityTypeKey), ct);

        return result.IsSuccess
            ? File(result.Value.Data, result.Value.ContentType, result.Value.FileName)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Full-replace save of one owner record's custom-field values.
    /// </summary>
    [HttpPut("{entityTypeKey}/{ownerId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SaveValues(
        string entityTypeKey,
        string ownerId,
        [FromBody] SaveCustomFieldValuesRequest request,
        CancellationToken ct = default
    )
    {
        var command = new SaveEntityCustomFieldValuesCommand(
            entityTypeKey,
            ownerId,
            request.Values ?? new Dictionary<string, object?>()
        );

        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Decrypts and reveals a single sensitive/restricted custom field value for an authorized user,
    /// recording an immutable security audit trail event.
    /// </summary>
    [HttpPost("{entityTypeKey}/{ownerId}/reveal/{fieldKey}")]
    [PermissionRequired("custom-fields.view-sensitive")]
    [ProducesResponseType(typeof(RevealCustomFieldValueResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RevealValue(
        string entityTypeKey,
        string ownerId,
        string fieldKey,
        CancellationToken ct = default
    )
    {
        var command = new RevealCustomFieldValueCommand(entityTypeKey, ownerId, fieldKey);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
