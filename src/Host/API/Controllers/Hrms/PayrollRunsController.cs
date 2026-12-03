using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands.Payroll;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.Payroll;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Endpoints for generating, inspecting, and recalculating payroll runs.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/payroll-runs")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("payroll")]
[Authorize]
[EnableRateLimiting("per-user")]
public class PayrollRunsController : ControllerBase
{
    private readonly ISender _mediator;

    public PayrollRunsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// List payroll runs, optionally filtered by payroll period.
    /// </summary>
    [HttpGet]
    [PermissionRequired("payroll.view")]
    public async Task<IActionResult> ListRuns(
        [FromQuery] string? periodId = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetPayrollRunsQuery(periodId, sortBy, sortDirection),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get details and employee breakdown for a payroll run.
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("payroll.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetPayrollRunByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Generate a new draft payroll run for a period.
    /// </summary>
    [HttpPost]
    [PermissionRequired("payroll.calculate")]
    public async Task<IActionResult> GenerateDraft(
        [FromBody] GenerateDraftPayrollRunRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GenerateDraftPayrollRunCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Recalculate an existing draft payroll run with latest HRMS facts.
    /// </summary>
    [HttpPost("{id}/recalculate")]
    [PermissionRequired("payroll.calculate")]
    public async Task<IActionResult> RecalculateDraft(
        string id,
        [FromBody] RecalculateDraftPayrollRunRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new RecalculateDraftPayrollRunCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get detailed calculation and line-item breakdown for an individual employee.
    /// </summary>
    [HttpGet("{id}/employees/{employeeResultId}")]
    [PermissionRequired("payroll.view")]
    public async Task<IActionResult> GetEmployeeBreakdown(
        string id,
        string employeeResultId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetEmployeePayrollBreakdownQuery(employeeResultId),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Finalize and immutably seal a calculated payroll run.
    /// </summary>
    [HttpPost("{id}/finalize")]
    [PermissionRequired("payroll.approve")]
    public async Task<IActionResult> Finalize(
        string id,
        [FromBody] FinalizePayrollRunRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new FinalizePayrollRunCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Record an audited external payment reference against a finalized payroll run.
    /// </summary>
    [HttpPost("{id}/payment-reference")]
    [PermissionRequired("payroll.approve")]
    public async Task<IActionResult> RecordPaymentReference(
        string id,
        [FromBody] RecordPayrollPaymentReferenceRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new RecordPayrollPaymentReferenceCommand(id, request),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Retrieve a confidential, printable payslip for an individual employee.
    /// </summary>
    [HttpGet("{id}/employees/{employeeResultId}/payslip")]
    [PermissionRequired("payroll.view")]
    public async Task<IActionResult> GetPayslip(
        string id,
        string employeeResultId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetEmployeePayslipQuery(id, employeeResultId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
