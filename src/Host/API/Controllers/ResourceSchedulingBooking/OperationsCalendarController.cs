using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ResourceSchedulingBooking.Application.DTOs;
using ResourceSchedulingBooking.Application.Queries;

namespace API.Controllers;

/// <summary>Bounded operator day-calendar read over RSB-owned allocation truth.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("ResourceSchedulingBooking")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public sealed class OperationsCalendarController : ControllerBase
{
    private readonly ISender _mediator;

    public OperationsCalendarController(ISender mediator) => _mediator = mediator;

    [HttpGet]
    [PermissionRequired("reservations.view")]
    [ProducesResponseType(typeof(OperationsCalendarResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetDay(
        [FromQuery] DateOnly? dateLocal,
        [FromQuery] string? timeZoneId,
        [FromQuery] string? resourceIds,
        CancellationToken ct = default)
    {
        var boundedResources = (resourceIds ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var result = await _mediator.Send(new GetOperationsCalendarQuery(
            dateLocal, timeZoneId ?? string.Empty, boundedResources), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
