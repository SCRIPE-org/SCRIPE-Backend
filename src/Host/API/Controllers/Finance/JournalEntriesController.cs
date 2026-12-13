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
/// Legal-entity scoped double-entry journal entry endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/finance/journals")]
[BelongsToModule("Finance")]
[API.Filters.Resource("finance.journals")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class JournalEntriesController : ControllerBase
{
    private readonly ISender _mediator;

    public JournalEntriesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Get paginated list of journal entries for a legal entity.</summary>
    [HttpGet]
    [PermissionRequired("finance.journals.view")]
    [ProducesResponseType(typeof(PagedResult<JournalEntryListResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string legalEntityId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? accountingPeriodId = null,
        [FromQuery] int? status = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Max(1, pageSize);
        pageSize = Math.Min(pageSize, 100);

        var result = await _mediator.Send(
            new GetJournalEntriesQuery(legalEntityId, page, pageSize, search, accountingPeriodId, status),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get detailed journal entry including ordered lines.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("finance.journals.view")]
    [ProducesResponseType(typeof(JournalEntryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetJournalEntryByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Create a balanced draft journal entry.</summary>
    [HttpPost]
    [PermissionRequired("finance.journals.create")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(
        [FromBody] CreateJournalEntryRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateJournalEntryCommand(
            request.LegalEntityId,
            request.AccountingPeriodId,
            request.EntryNumber,
            request.EntryDate,
            request.Description,
            request.CurrencyCode,
            request.Reference,
            request.Lines,
            request.SourceModule,
            request.SourceReference
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value }, new { id = result.Value })
            : this.ErrorResult(result.Error);
    }

    /// <summary>Update an existing draft journal entry.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("finance.journals.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateJournalEntryRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateJournalEntryCommand(
            id,
            request.AccountingPeriodId,
            request.EntryNumber,
            request.EntryDate,
            request.Description,
            request.CurrencyCode,
            request.Reference,
            request.Lines,
            request.RowVersion,
            request.SourceModule,
            request.SourceReference
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Approve a validated draft journal entry prior to posting.</summary>
    [HttpPost("{id}/approve")]
    [PermissionRequired("finance.journals.approve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Approve(
        string id,
        [FromBody] PostJournalEntryRequest? request = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new ApproveJournalEntryCommand(id, request?.RowVersion), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Atomically post a balanced journal entry into the general ledger.</summary>
    [HttpPost("{id}/post")]
    [PermissionRequired("finance.journals.post")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Post(
        string id,
        [FromBody] PostJournalEntryRequest? request = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new PostJournalEntryCommand(id, request?.RowVersion, request?.IdempotencyKey),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Create and post an opposite reversing journal entry with a required reason.</summary>
    [HttpPost("{id}/reverse")]
    [PermissionRequired("finance.journals.reverse")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Reverse(
        string id,
        [FromBody] ReverseJournalEntryRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new ReverseJournalEntryCommand(
                id,
                request.Reason,
                request.ReversalPeriodId,
                request.ReversalDate,
                request.RowVersion
            ),
            ct
        );
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value }, new { id = result.Value })
            : this.ErrorResult(result.Error);
    }

    /// <summary>Delete a draft journal entry.</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("finance.journals.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new DeleteJournalEntryCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
