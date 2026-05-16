using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Marketplace.Application.Commands;
using Marketplace.Application.DTOs;
using Marketplace.Application.Queries;

namespace API.Controllers.Marketplace;

/// <summary>
/// Marketplace App Categories — Manage the storefront category taxonomy.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/marketplace/categories")]
[Authorize]
[BelongsToModule("Marketplace")]
public class AppCategoryController(ISender mediator) : ControllerBase
{
    /// <summary>List all categories with their app counts</summary>
    [HttpGet]
    [AdminOnly]
    [PermissionRequired("applistings.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var result = await mediator.Send(new GetAppCategoriesQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get a single category by ID</summary>
    [HttpGet("{id:guid}")]
    [AdminOnly]
    [PermissionRequired("applistings.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new GetAppCategoryByIdQuery(id), ct);
        if (!result.IsSuccess) return NotFound(new { error = result.Error.Message });
        return Ok(result.Value);
    }

    /// <summary>Create a new marketplace category</summary>
    [HttpPost]
    [AdminOnly]
    [PermissionRequired("applistings.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateAppCategoryRequest request, CancellationToken ct)
    {
        var command = new CreateAppCategoryCommand(
            request.NameEn, request.NameAr, request.Slug,
            request.Icon, request.Description, request.SortOrder);

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return Created($"api/v1/marketplace/categories/{result.Value}", new { id = result.Value });
    }

    /// <summary>Update an existing category</summary>
    [HttpPut("{id:guid}")]
    [AdminOnly]
    [PermissionRequired("applistings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateAppCategoryRequest request, CancellationToken ct)
    {
        var command = new UpdateAppCategoryCommand(
            id, request.NameEn, request.NameAr, request.Slug,
            request.Icon, request.Description, request.SortOrder);

        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }

    /// <summary>Delete a category</summary>
    [HttpDelete("{id:guid}")]
    [AdminOnly]
    [PermissionRequired("applistings.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new DeleteAppCategoryCommand(id), ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return NoContent();
    }
}
