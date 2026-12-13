using Asp.Versioning;
using API.Extensions;
using Core.Application.Common;
using Core.Application.Authorization;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Finance.Application.Commands;
using Finance.Application.DTOs;
using Finance.Application.Queries;

namespace API.Controllers;

/// <summary>
/// AccountingAccount management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/finance/accounts")]
[BelongsToModule("Finance")]
[API.Filters.Resource("finance.accounts")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class AccountingAccountsController : ControllerBase
{
    private readonly ISender _mediator;

    public AccountingAccountsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of accountingAccounts
    /// </summary>
    [HttpGet]
    [PermissionRequired("finance.accounts.view")]
    [ProducesResponseType(typeof(PagedResult<AccountingAccountListResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string legalEntityId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] int? accountType = null,
        [FromQuery] bool? isActive = null,
        [FromQuery] bool? isPostable = null,
        [FromQuery] string? parentAccountId = null,
        [FromQuery] bool rootsOnly = false,
        CancellationToken ct = default)
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Max(1, pageSize);
        pageSize = Math.Min(pageSize, 100);

        var query = new GetAccountingAccountsQuery(legalEntityId, page, pageSize, search,
            accountType, isActive, isPostable, parentAccountId, rootsOnly);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get accountingAccount by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("finance.accounts.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetAccountingAccountByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new accountingAccount
    /// </summary>
    [HttpPost]
    [PermissionRequired("finance.accounts.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateAccountingAccountRequest request,
        CancellationToken ct = default)
    {
        var command = new CreateAccountingAccountCommand(
            request.Code,
            request.NameEn,
            request.NameAr,
            request.LegalEntityId,
            request.ParentAccountId,
            request.AccountType,
            request.NormalBalance,
            request.IsPostable
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return CreatedAtAction(nameof(GetById), new { id = result.Value }, result.Value);
    }

    /// <summary>
    /// Update an existing accountingAccount
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("finance.accounts.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateAccountingAccountRequest request,
        CancellationToken ct = default)
    {
        var command = new UpdateAccountingAccountCommand(
            id,
            request.Code,
            request.NameEn,
            request.NameAr,
            request.LegalEntityId,
            request.ParentAccountId,
            request.AccountType,
            request.NormalBalance,
            request.IsPostable,
            request.IsActive,
            request.RowVersion
            
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a accountingAccount (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("finance.accounts.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteAccountingAccountCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? NoContent()
            : this.ErrorResult(result.Error);
    }
}
