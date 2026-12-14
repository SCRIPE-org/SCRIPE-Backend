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

/// <summary>Legal-entity scoped operating expense category endpoints.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/finance/expense-categories")]
[BelongsToModule("Finance")]
[API.Filters.Resource("finance.expense-categories")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public sealed class ExpenseCategoriesController : ControllerBase
{
    private readonly ISender _mediator;

    public ExpenseCategoriesController(ISender mediator) => _mediator = mediator;

    [HttpGet]
    [PermissionRequired("finance.expenses.view")]
    [ProducesResponseType(typeof(PagedResult<ExpenseCategoryResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string legalEntityId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Max(1, pageSize);
        pageSize = Math.Min(pageSize, 100);

        var result = await _mediator.Send(
            new GetExpenseCategoriesQuery(legalEntityId, page, pageSize, search, isActive),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("finance.expense-categories.manage")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(
        [FromBody] CreateExpenseCategoryRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new CreateExpenseCategoryCommand(
                request.LegalEntityId,
                request.Code,
                request.NameEn,
                request.NameAr,
                request.Description,
                request.ParentCategoryId,
                request.DefaultExpenseAccountId,
                request.IsActive
            ),
            ct
        );
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, new { id = result.Value })
            : this.ErrorResult(result.Error);
    }

    [HttpPut("{id}")]
    [PermissionRequired("finance.expense-categories.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateExpenseCategoryRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new UpdateExpenseCategoryCommand(
                id,
                request.Code,
                request.NameEn,
                request.NameAr,
                request.Description,
                request.ParentCategoryId,
                request.DefaultExpenseAccountId,
                request.IsActive,
                request.RowVersion
            ),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpPatch("{id}/status")]
    [PermissionRequired("finance.expense-categories.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ToggleStatus(
        string id,
        [FromQuery] bool isActive,
        [FromQuery] long? rowVersion = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new ToggleExpenseCategoryStatusCommand(id, isActive, rowVersion),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
