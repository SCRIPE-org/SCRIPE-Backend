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
/// Read-only General Ledger endpoints derived strictly from posted double-entry journals.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/finance/ledger")]
[BelongsToModule("Finance")]
[API.Filters.Resource("finance.ledger")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class GeneralLedgerController : ControllerBase
{
    private readonly ISender _mediator;

    public GeneralLedgerController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Get general ledger opening, movements, running balance, and closing balance for an account.</summary>
    [HttpGet]
    [PermissionRequired("finance.ledger.view")]
    [ProducesResponseType(typeof(GeneralLedgerResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [FromQuery] string legalEntityId,
        [FromQuery] string accountingAccountId,
        [FromQuery] string? accountingPeriodId = null,
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        [FromQuery] string? branchId = null,
        [FromQuery] string? departmentId = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default
    )
    {
        var boundedPage = Math.Max(1, page);
        pageSize = Math.Min(pageSize, 200);
        if (pageSize < 1) pageSize = 1;
        var boundedPageSize = pageSize;
        var result = await _mediator.Send(
            new GetGeneralLedgerQuery(
                legalEntityId,
                accountingAccountId,
                accountingPeriodId,
                fromDate,
                toDate,
                branchId,
                departmentId,
                search,
                boundedPage,
                boundedPageSize
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Drill down from a general ledger movement into the underlying posted journal entry.</summary>
    [HttpGet("entries/{journalEntryId}")]
    [PermissionRequired("finance.ledger.view")]
    [ProducesResponseType(typeof(JournalEntryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEntryDetail(
        string journalEntryId,
        [FromQuery] string legalEntityId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetGeneralLedgerEntryDetailQuery(legalEntityId, journalEntryId),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
