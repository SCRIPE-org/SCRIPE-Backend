using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Finance.Application.DTOs;
using Finance.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Read-only Trial Balance endpoints derived dynamically from posted journal entries.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/finance/trial-balance")]
[BelongsToModule("Finance")]
[API.Filters.Resource("finance.trial-balance")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class TrialBalanceController : ControllerBase
{
    private readonly ISender _mediator;

    public TrialBalanceController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Get the six-column trial balance for a legal entity and optional fiscal year, period, or date window.</summary>
    [HttpGet]
    [PermissionRequired("finance.trial-balance.view")]
    [ProducesResponseType(typeof(TrialBalanceResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [FromQuery] string legalEntityId,
        [FromQuery] int? fiscalYear = null,
        [FromQuery] string? accountingPeriodId = null,
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        [FromQuery] string? branchId = null,
        [FromQuery] string? departmentId = null,
        [FromQuery] bool includeZeroBalances = false,
        [FromQuery] bool includeHierarchy = true,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetTrialBalanceQuery(
                legalEntityId,
                fiscalYear,
                accountingPeriodId,
                fromDate,
                toDate,
                branchId,
                departmentId,
                includeZeroBalances,
                includeHierarchy
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
