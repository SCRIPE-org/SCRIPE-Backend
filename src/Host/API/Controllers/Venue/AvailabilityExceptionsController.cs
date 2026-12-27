using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Venue.Application.Commands;
using Venue.Application.DTOs;
using Venue.Application.Queries;

namespace API.Controllers;

/// <summary>
/// Availability exception endpoints. Creates a dated override (opening or closure) for a
/// schedulable resource — layer 2 of the Architecture Map §7 precedence chain.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Venue")]
[API.Filters.Resource("availability-exceptions")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AvailabilityExceptionsController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>Initializes a new instance of <see cref="AvailabilityExceptionsController"/>.</summary>
    public AvailabilityExceptionsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of availability exceptions, optionally scoped to one resource.
    /// </summary>
    [HttpGet]
    [PermissionRequired("availability-exceptions.view")]
    [ProducesResponseType(
        typeof(PagedResult<AvailabilityExceptionListResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> GetAvailabilityExceptions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? resourceId = null,
        CancellationToken ct = default
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = new GetAvailabilityExceptionsQuery(page, pageSize, resourceId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get an availability exception by ID.
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("availability-exceptions.view")]
    [ProducesResponseType(typeof(AvailabilityExceptionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAvailabilityException(
        string id,
        CancellationToken ct = default
    )
    {
        var query = new GetAvailabilityExceptionByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a dated availability exception (opening or closure override) for a resource. An
    /// opening exception can never win over a hard safety closure (Blackout/MaintenanceBlock) —
    /// this endpoint never grants that privileged override.
    /// </summary>
    [HttpPost]
    [PermissionRequired("availability-exceptions.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAvailabilityException(
        [FromBody] CreateAvailabilityExceptionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateAvailabilityExceptionCommand(
            request.ResourceId,
            request.TimeZoneId,
            request.StartLocal,
            request.EndLocal,
            request.Mode,
            request.Reason,
            request.Priority
        );

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return this.ToIdempotentCreatedResult(
            result,
            $"/api/v1/availability-exceptions/{result.Value}",
            new { id = result.Value }
        );
    }
}
