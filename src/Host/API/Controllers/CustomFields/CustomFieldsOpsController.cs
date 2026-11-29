using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using CustomFields.Application.Commands;
using CustomFields.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// CustomFields one-shot operator/migration endpoints. Deliberately separate
/// from CustomFieldsController (day-to-day CRUD): these are rare, dangerous,
/// SuperAdmin-only data operations, not part of the regular admin surface.
/// See design spec §8 Wave 1 Step 1.2 and
/// reports/SCRIPE_CustomFields_Wave1_Step1.2_Backfill_Pre_Plan_Analysis.md.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/custom-fields/ops")]
[BelongsToModule("CustomFields")]
[API.Filters.Resource("custom-fields")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class CustomFieldsOpsController : ControllerBase
{
    private readonly ISender _mediator;

    public CustomFieldsOpsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// One-shot, idempotent backfill of FieldDefinition/FieldVersion/FieldOption
    /// from every live CustomField (Wave 1 Step 1.2). EntityFieldValue (values)
    /// is explicitly out of scope -- see the design spec's §4.1 correction note.
    /// SuperAdmin-only; re-checked in the handler, not just via this permission.
    /// Safe to call more than once -- already-backfilled definitions are skipped.
    /// </summary>
    [HttpPost("backfill-definitions")]
    [PermissionRequired("custom-fields.backfill")]
    [ProducesResponseType(typeof(BackfillFieldDefinitionsResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> BackfillFieldDefinitions(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new BackfillFieldDefinitionsCommand(), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// One-shot, idempotent historical backfill of EntityFieldValue from
    /// every live CustomFieldValue whose owning definition already has a
    /// FieldDefinition/FieldVersion twin (Wave 1 Step 1.3). SuperAdmin-only;
    /// re-checked in the handler, not just this attribute. Safe to call
    /// more than once.
    /// </summary>
    [HttpPost("backfill-values")]
    [PermissionRequired("custom-fields.backfill-values")]
    [ProducesResponseType(typeof(BackfillEntityFieldValuesResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> BackfillEntityFieldValues(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new BackfillEntityFieldValuesCommand(), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Read-only reconciliation report comparing CustomFieldValue and
    /// EntityFieldValue (Wave 1 Step 1.3). Row-count parity is a hard
    /// pass/fail; ValueOptionId non-null rate is reported, not gated.
    /// Wave 1 Step 1.4 (D22/D23) adds an optional <paramref name="entityTypeKey"/>
    /// scope -- an operator's per-entity-type pre-flight check before flipping
    /// that entity type's cutover flag -- plus a full scalar-mismatch count in
    /// the report itself. Omitting entityTypeKey preserves the exact pre-1.4
    /// unfiltered behavior. Step 1.4 final-review Fix 4 adds an optional
    /// <paramref name="tenantId"/> scope, since the cutover flag itself is
    /// per-tenant -- a global report proves nothing about any one tenant's
    /// readiness. Omitting tenantId preserves the exact prior (global) behavior.
    /// SuperAdmin-only; re-checked in the handler, not just via this permission
    /// -- same idiom as every other endpoint on this controller (this handler
    /// was the one gap: it read cross-tenant rows under only a PlatformOnly
    /// permission check, which admits any TenantId=null platform admin, not
    /// just the true super admin).
    /// </summary>
    [HttpGet("reconcile-values")]
    [PermissionRequired("custom-fields.reconcile-values")]
    [ProducesResponseType(typeof(ReconciliationReport), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ReconcileEntityFieldValues(
        [FromQuery] string? entityTypeKey = null,
        [FromQuery] Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new ReconcileEntityFieldValuesQuery(entityTypeKey, tenantId),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// One-shot, idempotent sweep for FieldDefinition twins whose source
    /// CustomField was soft-deleted before Step 1.4's delete-twin dual-write
    /// shipped (Wave 1 Step 1.5 Part A, D28). SuperAdmin-only; re-checked in
    /// the handler, not just via this permission. Safe to call more than
    /// once -- already-swept twins are simply not returned by the next run's
    /// lookup.
    /// </summary>
    [HttpPost("sweep-orphaned-twins")]
    [PermissionRequired("custom-fields.sweep-orphaned-twins")]
    [ProducesResponseType(typeof(OrphanSweepResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> SweepOrphanedFieldDefinitionTwins(
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new SweepOrphanedFieldDefinitionTwinsCommand(), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// One-shot, idempotent repair-sync that re-mirrors every existing
    /// FieldDefinition/FieldVersion/FieldOption twin against its live
    /// CustomField source's current state (Wave 1 Step 1.5 Part A, D27(d)),
    /// fixing twins created before the Update dual-write (Task 3) shipped.
    /// SuperAdmin-only; re-checked in the handler, not just this attribute.
    /// Safe to call more than once.
    /// </summary>
    [HttpPost("repair-twins")]
    [PermissionRequired("custom-fields.repair-twins")]
    [ProducesResponseType(typeof(RepairSyncResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RepairFieldDefinitionTwins(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new RepairFieldDefinitionTwinsCommand(), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// One-shot, re-runnable data move for the Date value type's transition
    /// from a UTC timestamp to a true calendar date (Wave 3.1 Task 6, ruling
    /// R6). Converts existing CustomFieldValue and EntityFieldValue rows'
    /// ValueDate residue into ValueDateOnly; ValueDate itself is left
    /// untouched (the rollback safety net). SuperAdmin-only; re-checked in
    /// the handler, not just via this permission. Paged and safe to call
    /// more than once or to interrupt -- see
    /// MoveDateValuesToDateOnlyCommandHandler's own doc comment.
    /// </summary>
    [HttpPost("move-date-values")]
    [PermissionRequired("custom-fields.move-date-values")]
    [ProducesResponseType(typeof(MoveDateValuesToDateOnlyResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> MoveDateValuesToDateOnly(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new MoveDateValuesToDateOnlyCommand(), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// One-shot, re-runnable backfill of <c>FieldGroup.StableKey</c> (Wave 6 row 6.5).
    ///
    /// <para>
    /// Must be run in every environment BEFORE the contract migration that adds the unique index on
    /// (TenantId, EntityTypeKey, StableKey). Every pre-existing group carries the column's
    /// empty-string default until this runs, so the index would reject the second row in any scope.
    /// </para>
    ///
    /// <para>
    /// Safe to call more than once -- rows that already have a key are skipped, and the ordering is
    /// deterministic so an interrupted run resumed later assigns the same keys it would have the first
    /// time. SuperAdmin-only, re-checked in the handler regardless of this permission.
    /// </para>
    /// </summary>
    [HttpPost("backfill-field-group-keys")]
    [PermissionRequired("custom-fields.backfill-field-group-keys")]
    [ProducesResponseType(typeof(FieldGroupStableKeyBackfillResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> BackfillFieldGroupStableKeys(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new BackfillFieldGroupStableKeysCommand(), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
