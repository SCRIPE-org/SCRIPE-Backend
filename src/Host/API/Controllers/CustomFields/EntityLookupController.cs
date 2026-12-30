using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using CustomFields.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Backs the record picker behind Custom Fields' EntityReference and UserReference value types: browse
/// the entity types you may point at, search one of them, and resolve a reference you already hold back
/// to a display name. Dispatches through <see cref="ISender"/> to the CustomFields Application handlers.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/entity-lookup")]
[BelongsToModule("CustomFields")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class EntityLookupController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>Initializes a new instance of <see cref="EntityLookupController"/>.</summary>
    public EntityLookupController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// The entity types this caller may actually pick from right now — registered, backed by a live
    /// provider in this deployment, and permitted.
    /// </summary>
    [HttpGet("types")]
    [ProducesResponseType(typeof(IReadOnlyList<EntityLookupTypeResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAvailableTypes(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetAvailableEntityLookupTypesQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// One page of selectable records of a given type — the picker's own list call.
    /// </summary>
    [HttpGet("{entityTypeKey}")]
    [ProducesResponseType(typeof(PagedResult<EntityLookupItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Search(
        string entityTypeKey,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new SearchEntityLookupQuery(entityTypeKey, search, page, pageSize),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Resolves one reference the caller already holds back to the record it points at.
    /// </summary>
    [HttpGet("{entityTypeKey}/{id}")]
    [ProducesResponseType(typeof(EntityLookupItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Resolve(
        string entityTypeKey,
        string id,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new ResolveEntityLookupQuery(entityTypeKey, id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
