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

/// <summary>
/// Leave Balance and movement ledger management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("leave-balances")]
[Authorize]
[EnableRateLimiting("per-user")]
public class LeaveBalancesController : ControllerBase
{
    private readonly ISender _mediator;

    public LeaveBalancesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of leave balances for a specific leave year
    /// </summary>
    [HttpGet]
    [PermissionRequired("leave-balances.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? year = null,
        [FromQuery] string? branchId = null,
        [FromQuery] string? departmentId = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var targetYear = year ?? DateTime.UtcNow.Year;

        var query = new GetLeaveBalancesQuery(
            targetYear,
            branchId,
            departmentId,
            search,
            page,
            pageSize,
            sortBy,
            sortDirection
        );
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get leave balance for a specific staff member and leave year
    /// </summary>
    [HttpGet("staff/{staffMemberId}")]
    [PermissionRequired("leave-balances.view")]
    public async Task<IActionResult> GetByStaff(
        string staffMemberId,
        [FromQuery] int? year = null,
        CancellationToken ct = default
    )
    {
        var targetYear = year ?? DateTime.UtcNow.Year;
        var result = await _mediator.Send(
            new GetStaffLeaveBalanceQuery(staffMemberId, targetYear),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get audit movement ledger for a staff member and leave year
    /// </summary>
    [HttpGet("staff/{staffMemberId}/movements")]
    [PermissionRequired("leave-balances.view")]
    public async Task<IActionResult> GetMovements(
        string staffMemberId,
        [FromQuery] int? year = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var targetYear = year ?? DateTime.UtcNow.Year;
        var result = await _mediator.Send(
            new GetLeaveBalanceMovementsQuery(staffMemberId, targetYear, sortBy, sortDirection),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Adjust an employee's annual leave balance with auditable provenance and idempotency
    /// </summary>
    [HttpPost("staff/{staffMemberId}/adjust")]
    [PermissionRequired("leave-balances.adjust")]
    public async Task<IActionResult> AdjustBalance(
        string staffMemberId,
        [FromQuery] int? year,
        [FromBody] AdjustLeaveBalanceRequest request,
        CancellationToken ct = default
    )
    {
        var targetYear = year ?? DateTime.UtcNow.Year;
        var result = await _mediator.Send(
            new AdjustLeaveBalanceCommand(staffMemberId, targetYear, request),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Set an employee's opening balance for a leave year
    /// </summary>
    [HttpPost("staff/{staffMemberId}/opening")]
    [PermissionRequired("leave-balances.adjust")]
    public async Task<IActionResult> SetOpeningBalance(
        string staffMemberId,
        [FromQuery] int? year,
        [FromBody] SetOpeningBalanceRequest request,
        CancellationToken ct = default
    )
    {
        var targetYear = year ?? DateTime.UtcNow.Year;
        var result = await _mediator.Send(
            new SetOpeningBalanceCommand(staffMemberId, targetYear, request),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Calculate and apply statutory annual leave entitlement according to Egypt Labour Law 14/2025
    /// </summary>
    [HttpPost("staff/{staffMemberId}/calculate-entitlement")]
    [PermissionRequired("leave-balances.adjust")]
    public async Task<IActionResult> CalculateEntitlement(
        string staffMemberId,
        [FromQuery] int? year,
        [FromBody] CalculateEntitlementRequest request,
        CancellationToken ct = default
    )
    {
        var targetYear = year ?? DateTime.UtcNow.Year;
        var result = await _mediator.Send(
            new CalculateAnnualEntitlementCommand(staffMemberId, targetYear, request),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Preview statutory entitlement calculation without persisting mutations
    /// </summary>
    [HttpPost("staff/{staffMemberId}/preview-entitlement")]
    [PermissionRequired("leave-balances.view")]
    public async Task<IActionResult> PreviewEntitlement(
        string staffMemberId,
        [FromQuery] int? year,
        [FromBody] CalculateEntitlementRequest request,
        CancellationToken ct = default
    )
    {
        var targetYear = year ?? DateTime.UtcNow.Year;
        var result = await _mediator.Send(
            new CalculateAnnualEntitlementPreviewQuery(staffMemberId, targetYear, request),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Execute annual leave carryover roll from prior year to next year
    /// </summary>
    [HttpPost("carryover")]
    [PermissionRequired("leave-balances.adjust")]
    public async Task<IActionResult> ExecuteCarryover(
        [FromBody] ExecuteCarryoverRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new ExecuteAnnualLeaveCarryoverCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Record non-monetary leave settlement (e.g. employee exit handoff to payroll)
    /// </summary>
    [HttpPost("settlement")]
    [PermissionRequired("leave-balances.adjust")]
    public async Task<IActionResult> RecordSettlement(
        [FromBody] RecordSettlementRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new RecordLeaveSettlementCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
