using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using DataTransfer.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.DataTransfer;

/// <summary>
/// Legacy CSV attendance preview/import bridge delegating DataTransfer validation and execution through <see cref="ISender"/>.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/attendance-records")]
[Route("api/v{version:apiVersion}/AttendanceRecords")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("attendance-records")]
[Authorize]
[EnableRateLimiting("per-user")]
public sealed class AttendanceCsvImportController(ISender mediator) : ControllerBase
{
    /// <summary>
    /// Previews CSV attendance import rows after DataTransfer security and dry-run validation.
    /// </summary>
    [HttpPost("import/preview")]
    [PermissionRequired("attendance-records.import")]
    public async Task<IActionResult> PreviewCsv(
        [FromBody] ImportAttendanceCsvRequest request,
        CancellationToken ct = default
    )
    {
        var dryRunResult = await mediator.Send(
            new RunAttendanceCsvDryRunCommand(
                request.CsvContent,
                request.DefaultTimezone,
                request.OverwriteExistingNonCorrected
            ),
            ct
        );
        if (!dryRunResult.IsSuccess)
            return this.ErrorResult(dryRunResult.Error);

        if (!dryRunResult.Value.HasRowsToPreview)
            return Ok(new CsvAttendanceImportPreviewResponse(0, 0, 0, 0, 0, []));

        var result = await mediator.Send(
            new PreviewHrmsAttendanceBatchQuery(request.CsvContent, request.DefaultTimezone),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Executes CSV attendance import through DataTransfer orchestration.
    /// </summary>
    [HttpPost("import")]
    [PermissionRequired("attendance-records.import")]
    public async Task<IActionResult> ImportCsv(
        [FromBody] ImportAttendanceCsvRequest request,
        CancellationToken ct = default
    )
    {
        var execResult = await mediator.Send(
            new ExecuteAttendanceCsvImportCommand(
                request.CsvContent,
                request.DefaultTimezone,
                request.OverwriteExistingNonCorrected
            ),
            ct
        );
        if (!execResult.IsSuccess)
            return this.ErrorResult(execResult.Error);

        var outcome = execResult.Value;
        return Ok(
            new CsvAttendanceImportResultResponse(
                ProcessedCount: outcome.ProcessedCount,
                CreatedCount: outcome.CreatedCount,
                UpdatedCount: outcome.UpdatedCount,
                SkippedCount: outcome.SkippedCount,
                Errors: outcome.Errors
            )
        );
    }
}
