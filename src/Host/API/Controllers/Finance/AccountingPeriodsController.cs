using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Legal-entity scoped accounting period management endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/finance/periods")]
[BelongsToModule("Finance")]
[API.Filters.Resource("finance.periods")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class AccountingPeriodsController : ControllerBase
{
    private readonly ISender _mediator;

    public AccountingPeriodsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Get paginated list of accounting periods for a legal entity.</summary>
    [HttpGet]
    [PermissionRequired("finance.periods.view")]
    [ProducesResponseType(typeof(PagedResult<AccountingPeriodListResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string legalEntityId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] int? fiscalYear = null,
        [FromQuery] int? status = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Max(1, pageSize);
        pageSize = Math.Min(pageSize, 100);

        var query = new GetAccountingPeriodsQuery(
            legalEntityId,
            page,
            pageSize,
            search,
            fiscalYear,
            status
        );
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get accounting period details by encrypted ID.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("finance.periods.view")]
    [ProducesResponseType(typeof(AccountingPeriodResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetAccountingPeriodByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Create a new accounting period.</summary>
    [HttpPost]
    [PermissionRequired("finance.periods.create")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(
        [FromBody] CreateAccountingPeriodRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateAccountingPeriodCommand(
            request.LegalEntityId,
            request.Code,
            request.NameEn,
            request.NameAr,
            request.FiscalYear,
            request.PeriodNumber,
            request.StartDate,
            request.EndDate
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value }, new { id = result.Value })
            : this.ErrorResult(result.Error);
    }

    /// <summary>Update an open accounting period.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("finance.periods.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateAccountingPeriodRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateAccountingPeriodCommand(
            id,
            request.Code,
            request.NameEn,
            request.NameAr,
            request.FiscalYear,
            request.PeriodNumber,
            request.StartDate,
            request.EndDate,
            request.RowVersion
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Close an open accounting period.</summary>
    [HttpPost("{id}/close")]
    [PermissionRequired("finance.periods.close")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Close(
        string id,
        [FromBody] TransitionAccountingPeriodRequest? request = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new CloseAccountingPeriodCommand(id, request?.RowVersion),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Reopen a closed accounting period.</summary>
    [HttpPost("{id}/reopen")]
    [PermissionRequired("finance.periods.reopen")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reopen(
        string id,
        [FromBody] TransitionAccountingPeriodRequest? request = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new ReopenAccountingPeriodCommand(id, request?.RowVersion),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Permanently lock an open or closed accounting period.</summary>
    [HttpPost("{id}/lock")]
    [PermissionRequired("finance.periods.lock")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Lock(
        string id,
        [FromBody] TransitionAccountingPeriodRequest? request = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new LockAccountingPeriodCommand(id, request?.RowVersion),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
