using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.EditionCategories.CreateEditionCategory;
using Entitlements.Application.Commands.EditionCategories.DeleteEditionCategory;
using Entitlements.Application.Commands.EditionCategories.UpdateEditionCategory;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.EditionCategories.GetEditionCategories;
using Entitlements.Application.Queries.EditionCategories.GetEditionCategoryById;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Edition category management endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Entitlements")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class EditionCategoriesController : ControllerBase
{
    private readonly ISender _mediator;

    public EditionCategoriesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Get paginated list of edition categories.</summary>
    [HttpGet]
    [PermissionRequired("editions.view")]
    [ProducesResponseType(
        typeof(PagedResult<EditionCategoryListResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> GetEditionCategories(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var query = new GetEditionCategoriesQuery(page, pageSize, search);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get edition category by ID.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("editions.view")]
    [ProducesResponseType(typeof(EditionCategoryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEditionCategory(string id, CancellationToken ct = default)
    {
        var query = new GetEditionCategoryByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Create a new edition category.</summary>
    [HttpPost]
    [PermissionRequired("editions.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateEditionCategory(
        [FromBody] CreateEditionCategoryRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateEditionCategoryCommand(
            request.Name,
            request.DisplayNameEn,
            request.DisplayNameAr,
            request.Description,
            request.SortOrder
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? CreatedAtAction(
                nameof(GetEditionCategory),
                new { id = result.Value },
                new { id = result.Value }
            )
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Update an existing edition category.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("editions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateEditionCategory(
        string id,
        [FromBody] UpdateEditionCategoryRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateEditionCategoryCommand(
            id,
            request.Name,
            request.DisplayNameEn,
            request.DisplayNameAr,
            request.Description,
            request.SortOrder
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Delete an edition category (soft delete).</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("editions.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeleteEditionCategory(
        string id,
        CancellationToken ct = default
    )
    {
        var command = new DeleteEditionCategoryCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }
}
