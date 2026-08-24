using API.Extensions;
using Asp.Versioning;
using Core.Application.Common;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using CustomFields.Application.Commands;
using CustomFields.Domain.Enums;
using CustomFields.Application.DTOs;
using CustomFields.Application.TypeChange;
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
        request.FieldGroupId,
        // OptionsAr was added to the request DTO and the command in the Wave 5 bilingual-options
        // change but never forwarded here, so Arabic option labels were silently dropped. The
        // trailing-optional-parameter convention is what hid it: adding the parameter compiled
        // everywhere, so nothing pointed at this call site. CustomFieldsControllerMappingTests now
        // pins every request property against its command counterpart by reflection.
        request.OptionsAr,
        request.Sensitivity,
        request.IsExportable,
        request.ReferenceTargetEntityTypeKey,
        request.Scope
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
        request.FieldGroupId,
        // Same dropped-parameter bug as the create path above; same fix.
        request.OptionsAr,
        request.Sensitivity,
        request.IsExportable,
        request.ReferenceTargetEntityTypeKey,
        request.Scope,
        request.IsGlobal
        );

        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a customField (soft delete).
    ///
    /// <para>
    /// Refuses with 409 <c>ENTITY_HAS_DEPENDENT_CHILDREN</c> when the definition still holds stored
    /// values, naming how many and across how many record types (Wave 6 row 6.3). Pass
    /// <c>force=true</c> to proceed anyway. The delete is soft, but the retention job purges the
    /// values by database cascade once the window passes, so the refusal exists to turn a silent,
    /// delayed data loss into a question. It is a data-integrity confirmation, not a privilege check
    /// -- anyone who may delete the field may force it.
    /// </para>
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("custom-fields.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteCustomField(
        string id,
        [FromQuery] bool force = false,
        CancellationToken ct = default)
    {
        var command = new DeleteCustomFieldCommand(id, force);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Exports custom-field DEFINITIONS as an XLSX workbook (Wave 6 row 6.4).
    ///
    /// <para>
    /// Definitions only -- what fields exist, of what type, with what configuration. Stored VALUES are
    /// not included; that export is blocked on the per-record read-authorization prerequisite.
    /// </para>
    ///
    /// <para>
    /// Fields the caller is restricted from seeing are omitted from the file. That filtering happens
    /// in the handler on purpose: the response-projection middleware only rewrites JSON bodies, so no
    /// file response in this product receives field-level security from it.
    /// </para>
    /// </summary>
    [HttpGet("export")]
    [PermissionRequired("custom-fields.export")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ExportCustomFieldDefinitions(
        [FromQuery] string? entityTypeKey = null,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new ExportCustomFieldDefinitionsQuery(entityTypeKey), ct);

        return result.IsSuccess
            ? File(result.Value.Data, result.Value.ContentType, result.Value.FileName)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Exports a portable custom-field schema as JSON (Wave 6 row 6.5).
    ///
    /// <para>
    /// Every identifier in the bundle is a NATURAL key -- <c>(entityTypeKey, key)</c> for a definition,
    /// <c>(entityTypeKey, stableKey)</c> for a group. No Guids and no encrypted ids: both are
    /// per-environment, and an encrypted id is not even stable within one, so a bundle carrying either
    /// would import as a pile of unrelated new rows.
    /// </para>
    ///
    /// <para>
    /// Contains no values, no tenant identifiers and no timestamps. It describes shape, so two exports
    /// of the same schema are byte-identical and can be diffed.
    /// </para>
    ///
    /// <para>
    /// Fields the caller is restricted from seeing are omitted, applied in the handler for the same
    /// reason the spreadsheet export does it: the response-projection middleware only rewrites JSON
    /// bodies it recognises as a normal payload, and a schema bundle must not become a read-around.
    /// </para>
    /// </summary>
    /// <summary>
    /// Changes a field's value type, converting every stored value (Wave 6 row 6.2).
    ///
    /// <para>
    /// Two-phase and refuses rather than partially converting. The handler first walks every value
    /// writing nothing; if one row cannot convert, the whole change is refused and the offending rows
    /// are returned identified by their OWNER record, which is the only thing an admin can open. Only a
    /// completely clean check proceeds to write.
    /// </para>
    ///
    /// <para>
    /// Returns 200 for a refusal as well as for a success — the response carries <c>applied</c>, and a
    /// refusal is a reported outcome the caller acts on, not a request error. A conversion classified
    /// as lossy needs <c>confirmDataLoss</c>; one classified as impossible is refused outright and no
    /// flag overrides it.
    /// </para>
    ///
    /// <para>
    /// SuperAdmin only, re-checked in the handler. The response carries a <c>jobRunId</c> which is the
    /// ONLY way to roll the change back — there is no way to list or discover runs, so a caller either
    /// keeps the handle from the operation they performed or cannot undo it.
    /// </para>
    /// </summary>
    [HttpPost("{id}/change-type")]
    [PermissionRequired("custom-fields.update")]
    [ProducesResponseType(typeof(ChangeFieldTypeResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ChangeFieldType(
        string id,
        [FromBody] ChangeFieldTypeRequest request,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new ChangeFieldTypeCommand(id, request.TargetType, request.ConfirmDataLoss), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Undoes one type-change run, restoring every value it converted.
    ///
    /// <para>
    /// Reports partial failure rather than success: a value row deleted since the change, or a snapshot
    /// that cannot be read, is counted and returned. A rollback that silently skipped either would tell
    /// an operator their data was restored while leaving converted values in place.
    /// </para>
    ///
    /// <para>
    /// 404 when no restorable snapshots exist, and deliberately indistinguishable from an expired
    /// retention window — telling a caller which it was would confirm that a given run id once existed.
    /// </para>
    /// </summary>
    [HttpPost("change-type/{jobRunId:guid}/rollback")]
    [PermissionRequired("custom-fields.update")]
    [ProducesResponseType(typeof(RollbackFieldTypeChangeResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RollbackFieldTypeChange(
        Guid jobRunId,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new RollbackFieldTypeChangeCommand(jobRunId), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("schema")]
    [PermissionRequired("custom-fields.export")]
    [ProducesResponseType(typeof(SchemaBundle), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ExportSchema(
        [FromQuery] string? entityTypeKey = null,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new ExportSchemaQuery(entityTypeKey), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Imports a portable custom-field schema bundle (Wave 6 row 6.5's IMPORT half) -- the exact
    /// JSON shape <see cref="ExportSchema"/> produces, posted back to create what does not already
    /// exist.
    ///
    /// <para>
    /// DECIDED COLLISION POLICY: a field group whose <c>StableKey</c> already exists for its
    /// entity type is REFUSED -- nothing is created or updated for it -- and reported back as
    /// Skipped, never as a partial update. Only genuinely new groups, and the fields the bundle
    /// describes for them, are created. See <see cref="ImportSchemaBundleCommand"/>'s own doc
    /// comment for the full policy, the one-transaction-per-call guarantee, and why this command's
    /// scope is field groups and their member fields rather than the whole bundle.
    /// </para>
    ///
    /// <para>
    /// Gated on BOTH <c>custom-field-groups.create</c> and <c>custom-fields.create</c> -- the same
    /// two permissions a single field-group create and a single custom-field create already
    /// require. An import is a bulk create of both kinds of row, not a new authorization concept;
    /// ASP.NET Core combines multiple <c>[PermissionRequired]</c> attributes on one action with AND
    /// semantics, so a caller needs both.
    /// </para>
    /// </summary>
    [HttpPost("schema/import")]
    [PermissionRequired("custom-field-groups.create")]
    [PermissionRequired("custom-fields.create")]
    [ProducesResponseType(typeof(ImportSchemaBundleResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ImportSchema(
        [FromBody] SchemaBundle bundle,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new ImportSchemaBundleCommand(bundle), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// How much data one custom field is carrying, and what deleting it would cost
    /// (Wave 6 row 6.3).
    ///
    /// <para>
    /// <c>isPlatformWideScope</c> says whether the counts span every organisation or only the
    /// caller's own. For a platform-owned field the two differ by orders of magnitude and nothing
    /// about the numbers reveals which was returned, so a client must label them from that flag
    /// rather than assume.
    /// </para>
    ///
    /// <para>
    /// Gate a delete-confirmation dialog on <c>wouldDestroyDataOnDelete</c> rather than re-deriving
    /// the condition from the counts -- that flag and the server's own refusal are decided by the
    /// same expression, so they cannot disagree.
    /// </para>
    /// </summary>
    [HttpGet("{id}/usage")]
    [PermissionRequired("custom-fields.view-usage")]
    [ProducesResponseType(typeof(FieldUsageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCustomFieldUsage(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetFieldUsageQuery(id), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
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

/// <summary>
/// Body for <c>POST /custom-fields/{id}/change-type</c>.
/// </summary>
/// <param name="TargetType">The value type to change the field to.</param>
/// <param name="ConfirmDataLoss">
/// Required when the conversion is classified as lossy. Has no effect on a conversion classified as
/// impossible — those are refused outright, and there is deliberately no flag that overrides them.
/// </param>
public sealed record ChangeFieldTypeRequest(
    CustomFieldValueType TargetType,
    bool ConfirmDataLoss = false);
