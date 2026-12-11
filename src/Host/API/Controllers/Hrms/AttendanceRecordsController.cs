using System.Text;
using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.DataExchange;
using Core.Infrastructure.Architecture;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.DTOs;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("attendance-records")]
[Authorize]
[EnableRateLimiting("per-user")]
public class AttendanceRecordsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IDataExchangeOrchestrator _dataExchangeOrchestrator;
    private readonly ISpreadsheetStreamEngine? _streamEngine;

    public AttendanceRecordsController(
        ISender mediator,
        IDataExchangeOrchestrator dataExchangeOrchestrator,
        ISpreadsheetStreamEngine? streamEngine = null
    )
    {
        _mediator = mediator;
        _dataExchangeOrchestrator = dataExchangeOrchestrator;
        _streamEngine = streamEngine;
    }

    [HttpGet]
    [PermissionRequired("attendance-records.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] DateOnly startDate,
        [FromQuery] DateOnly endDate,
        [FromQuery] string? branchId = null,
        [FromQuery] string? staffMemberId = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetAttendanceRecordsQuery(
                startDate,
                endDate,
                branchId,
                staffMemberId,
                sortBy,
                sortDirection
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}")]
    [PermissionRequired("attendance-records.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetAttendanceRecordByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("attendance-records.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateManualAttendancePunchRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new CreateManualAttendancePunchCommand(request), ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : this.ErrorResult(result.Error);
    }

    [HttpPut("{id}")]
    [PermissionRequired("attendance-records.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateAttendancePunchRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new UpdateAttendancePunchCommand(id, request), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Legacy CSV preview endpoint retained for HRMS Attendance modal compatibility;
    /// delegates OWASP upload inspection and dry-run gates through <see cref="IDataExchangeOrchestrator"/>
    /// and batch row evaluation via <see cref="PreviewHrmsAttendanceBatchQuery"/>.
    /// </summary>
    [HttpPost("import/preview")]
    [PermissionRequired("attendance-records.import")]
    public async Task<IActionResult> PreviewCsv(
        [FromBody] ImportAttendanceCsvRequest request,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.CsvContent))
        {
            return Ok(new CsvAttendanceImportPreviewResponse(0, 0, 0, 0, 0, []));
        }

        await using var ms = new MemoryStream(Encoding.UTF8.GetBytes(request.CsvContent));
        var inspect = await _dataExchangeOrchestrator.InspectUploadAsync(
            "hrms.attendance",
            ms,
            "attendance-preview.csv",
            multiSheet: false,
            ct
        );
        if (inspect.IsFailure)
        {
            return inspect.Error.Code == "DataTransfer.EmptyFile"
                ? Ok(new CsvAttendanceImportPreviewResponse(0, 0, 0, 0, 0, []))
                : this.ErrorResult(inspect.Error);
        }

        var sheet = inspect.Value.Sheets.FirstOrDefault();
        if (sheet is null || sheet.IsEmpty || sheet.EstimatedRowCount == 0)
        {
            return Ok(new CsvAttendanceImportPreviewResponse(0, 0, 0, 0, 0, []));
        }

        var mappings = BuildAutoMappings(sheet);
        if (mappings.Count > 0)
        {
            var dryRun = await _dataExchangeOrchestrator.DryRunAsync(
                new DataExchangeDryRunRequestDto(
                    UploadId: inspect.Value.UploadId,
                    Format: "csv",
                    EntityKey: "hrms.attendance",
                    IsMultiSheet: false,
                    Mode: request.OverwriteExistingNonCorrected
                        ? DataExchangeImportMode.Upsert
                        : DataExchangeImportMode.Insert,
                    OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                    AllowCreateMissingLookups: false,
                    TimeZoneId: request.DefaultTimezone,
                    Mappings: mappings,
                    SheetMappings: null
                ),
                ct
            );
            if (dryRun.IsFailure)
                return this.ErrorResult(dryRun.Error);
        }

        var result = await _mediator.Send(
            new PreviewHrmsAttendanceBatchQuery(request.CsvContent, request.DefaultTimezone),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Legacy CSV import endpoint retained for HRMS Attendance modal and E2E compatibility;
    /// delegates execution cleanly through <see cref="IDataExchangeOrchestrator"/> (<c>hrms.attendance</c>).
    /// </summary>
    [HttpPost("import")]
    [PermissionRequired("attendance-records.import")]
    public async Task<IActionResult> ImportCsv(
        [FromBody] ImportAttendanceCsvRequest request,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(request.CsvContent))
        {
            return Ok(new CsvAttendanceImportResultResponse(0, 0, 0, 0, []));
        }

        await using var ms = new MemoryStream(Encoding.UTF8.GetBytes(request.CsvContent));
        var inspect = await _dataExchangeOrchestrator.InspectUploadAsync(
            "hrms.attendance",
            ms,
            "attendance-import.csv",
            multiSheet: false,
            ct
        );
        if (inspect.IsFailure)
        {
            return inspect.Error.Code == "DataTransfer.EmptyFile"
                ? Ok(new CsvAttendanceImportResultResponse(0, 0, 0, 0, []))
                : this.ErrorResult(inspect.Error);
        }

        var sheet = inspect.Value.Sheets.FirstOrDefault();
        if (sheet is null || sheet.IsEmpty || sheet.EstimatedRowCount == 0)
        {
            return Ok(new CsvAttendanceImportResultResponse(0, 0, 0, 0, []));
        }

        var mappings = BuildAutoMappings(sheet);
        var execRes = await _dataExchangeOrchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                UploadId: inspect.Value.UploadId,
                Format: "csv",
                OriginalFileName: "attendance-import.csv",
                EntityKey: "hrms.attendance",
                IsMultiSheet: false,
                Mode: request.OverwriteExistingNonCorrected
                    ? DataExchangeImportMode.Upsert
                    : DataExchangeImportMode.Insert,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: request.DefaultTimezone,
                Mappings: mappings,
                SheetMappings: null,
                RunInBackground: false
            ),
            ct
        );
        if (execRes.IsFailure)
            return this.ErrorResult(execRes.Error);

        var exec = execRes.Value;
        var errors = await ExtractRejectedRowErrorsAsync(exec, ct);

        return Ok(
            new CsvAttendanceImportResultResponse(
                ProcessedCount: exec.TotalRows,
                CreatedCount: exec.CreatedRows,
                UpdatedCount: exec.UpdatedRows,
                SkippedCount: exec.RejectedRows,
                Errors: errors
            )
        );
    }

    private static List<DataExchangeColumnMapping> BuildAutoMappings(
        DataExchangeInspectedSheetDto sheet
    ) =>
        sheet
            .SuggestedMappings.Where(m =>
                !m.IsDiagnosticColumn && !string.IsNullOrWhiteSpace(m.TargetFieldKey)
            )
            .Select(m => new DataExchangeColumnMapping(m.SourceColumnHeader, m.TargetFieldKey!))
            .ToList();

    private async Task<List<string>> ExtractRejectedRowErrorsAsync(
        DataExchangeExecuteImportResponseDto exec,
        CancellationToken ct
    )
    {
        var errors = new List<string>();
        if (exec.RejectedRows <= 0)
            return errors;

        if (exec.HasRejectedWorkbook && _streamEngine is not null)
        {
            var artifact = await _dataExchangeOrchestrator.DownloadArtifactAsync(
                exec.JobId,
                "rejected",
                ct
            );
            if (artifact.IsSuccess)
            {
                await using var stream = artifact.Value.Content;
                await foreach (
                    var row in _streamEngine.ReadRowsAsync(
                        stream,
                        artifact.Value.FileName,
                        null,
                        ct
                    )
                )
                {
                    row.Cells.TryGetValue("_RowNumber", out var rowNum);
                    row.Cells.TryGetValue("_ErrorMessage", out var msg);
                    var displayRow = !string.IsNullOrWhiteSpace(rowNum)
                        ? rowNum
                        : row.RowNumber.ToString();
                    if (!string.IsNullOrWhiteSpace(msg))
                        errors.Add($"Row {displayRow}: {msg}");
                }
            }
        }

        if (errors.Count == 0 && !string.IsNullOrWhiteSpace(exec.ErrorSummary))
            errors.Add(exec.ErrorSummary);

        return errors;
    }

    // ── Sprint 3: Audited Corrections, Overtime Authorization & Reports ──

    [HttpPost("{id}/corrections")]
    [PermissionRequired("attendance-records.correct")]
    public async Task<IActionResult> SubmitCorrection(
        string id,
        [FromBody] SubmitAttendanceCorrectionRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new SubmitAttendanceCorrectionCommand(id, request), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}/corrections")]
    [PermissionRequired("attendance-records.view")]
    public async Task<IActionResult> GetCorrections(
        string id,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetAttendanceCorrectionsQuery(id, sortBy, sortDirection),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/overtime/approve")]
    [PermissionRequired("attendance-records.approve-overtime")]
    public async Task<IActionResult> ApproveOvertime(
        string id,
        [FromBody] ApproveOvertimeRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new ApproveOvertimeCommand(id, request), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpPost("confirm-absence")]
    [PermissionRequired("attendance-records.confirm-absence")]
    public async Task<IActionResult> ConfirmAbsence(
        [FromBody] ConfirmAbsenceRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new ConfirmAbsenceCommand(request), ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : this.ErrorResult(result.Error);
    }

    [HttpGet("reports/summary")]
    [API.Filters.Resource("attendance-reports")]
    [PermissionRequired("attendance-reports.view")]
    public async Task<IActionResult> GetPeriodSummary(
        [FromQuery] DateOnly startDate,
        [FromQuery] DateOnly endDate,
        [FromQuery] string? branchId = null,
        [FromQuery] string? staffMemberId = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetPeriodAttendanceSummaryQuery(
                startDate,
                endDate,
                branchId,
                staffMemberId,
                sortBy,
                sortDirection
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
