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
/// Public Holiday calendar management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("public-holidays")]
[Authorize]
[EnableRateLimiting("per-user")]
public class PublicHolidaysController : ControllerBase
{
    private readonly ISender _mediator;

    public PublicHolidaysController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get public holidays for a given year and optional branch
    /// </summary>
    [HttpGet]
    [PermissionRequired("public-holidays.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? year = null,
        [FromQuery] string? branchId = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var targetYear = year ?? DateTime.UtcNow.Year;
        var result = await _mediator.Send(
            new GetPublicHolidaysQuery(targetYear, branchId, sortBy, sortDirection),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new public holiday
    /// </summary>
    [HttpPost]
    [PermissionRequired("public-holidays.manage")]
    public async Task<IActionResult> Create(
        [FromBody] CreatePublicHolidayRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new CreatePublicHolidayCommand(request), ct);
        return result.IsSuccess ? StatusCode(201, result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update an existing public holiday
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("public-holidays.manage")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdatePublicHolidayRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new UpdatePublicHolidayCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a public holiday
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("public-holidays.manage")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new DeletePublicHolidayCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
