using API.Extensions;
using Asp.Versioning;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using CustomFields.Application.Commands;
using CustomFields.Application.Queries;
using AstraFlow.Mediator;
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
    /// </summary>
    [HttpGet("reconcile-values")]
    [PermissionRequired("custom-fields.reconcile-values")]
    [ProducesResponseType(typeof(ReconciliationReport), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ReconcileEntityFieldValues(
        [FromQuery] string? entityTypeKey = null, [FromQuery] Guid? tenantId = null, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new ReconcileEntityFieldValuesQuery(entityTypeKey, tenantId), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
