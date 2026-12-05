using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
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

    public AttendanceRecordsController(ISender mediator)
    {
        _mediator = mediator;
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

    [HttpPost("import/preview")]
    [PermissionRequired("attendance-records.import")]
    public async Task<IActionResult> PreviewCsv(
        [FromBody] ImportAttendanceCsvRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new PreviewAttendanceCsvImportCommand(request.CsvContent, request.DefaultTimezone),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("import")]
    [PermissionRequired("attendance-records.import")]
    public async Task<IActionResult> ImportCsv(
        [FromBody] ImportAttendanceCsvRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new ImportAttendanceCsvCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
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
