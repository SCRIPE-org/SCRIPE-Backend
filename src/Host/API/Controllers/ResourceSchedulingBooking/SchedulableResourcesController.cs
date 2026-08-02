using Asp.Versioning;
using Core.Application.Common;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using ResourceSchedulingBooking.Application.Commands;
using ResourceSchedulingBooking.Application.DTOs;
using ResourceSchedulingBooking.Application.Queries;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
      /// SchedulableResource management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("ResourceSchedulingBooking")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class SchedulableResourcesController : ControllerBase
{
private readonly ISender _mediator;

public SchedulableResourcesController(ISender mediator)
{
_mediator = mediator;
}

/// <summary>
      /// Get paginated list of schedulableResources
      /// </summary>
[HttpGet]
[PermissionRequired("schedulable-resources.view")]
[ProducesResponseType(typeof(PagedResult<SchedulableResourceListResponse>), StatusCodes.Status200OK)]
      public async Task<IActionResult> GetSchedulableResources(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? search = null,
            CancellationToken ct = default)
            {
            // P5.3: Cap pageSize to prevent abuse
            pageSize = Math.Min(pageSize, 100);

            var query = new GetSchedulableResourcesQuery(page, pageSize, search);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Get schedulableResource by ID
                  /// </summary>
            [HttpGet("{id}")]
            [PermissionRequired("schedulable-resources.view")]
            [ProducesResponseType(typeof(SchedulableResourceResponse), StatusCodes.Status200OK)]
            [ProducesResponseType(StatusCodes.Status404NotFound)]
            public async Task<IActionResult> GetSchedulableResource(string id, CancellationToken ct = default)
                  {
                  var query = new GetSchedulableResourceByIdQuery(id);
                  var result = await _mediator.Send(query, ct);

                  return result.IsSuccess
                  ? Ok(result.Value)
                  : NotFound(new { error = result.Error.Message });
                  }

                  /// <summary>
                        /// Create a new schedulableResource
                        /// </summary>
                  [HttpPost]
                  [PermissionRequired("schedulable-resources.create")]
                  [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
                  [ProducesResponseType(StatusCodes.Status400BadRequest)]
                  [ProducesResponseType(StatusCodes.Status409Conflict)]
                  public async Task<IActionResult> CreateSchedulableResource(
                        [FromBody] CreateSchedulableResourceRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new CreateSchedulableResourceCommand(
                        request.FacilityResourceProfileId,
                        request.Name,
                        request.Description,
                        request.ParentSchedulableResourceId,
                        request.IsComposite,
                        request.NamedUnitLabel,
                        request.UnitCount,
                        request.AllocationMode,
                        request.MaxConcurrentUsage
                        );

                        var result = await _mediator.Send(command, ct);

                        if (!result.IsSuccess)
                        {
                        return result.Error.Type switch
                        {
                        ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                        _ => BadRequest(new { error = result.Error.Message }),
                        };
                        }

                        return Created($"/api/v1/schedulable-resources/{result.Value}", new { id = result.Value });
                        }

                        /// <summary>
                              /// Update a schedulableResource
                              /// </summary>
                        [HttpPut("{id}")]
                        [PermissionRequired("schedulable-resources.update")]
                        [ProducesResponseType(StatusCodes.Status204NoContent)]
                        [ProducesResponseType(StatusCodes.Status404NotFound)]
                        public async Task<IActionResult> UpdateSchedulableResource(
                              string id,
                              [FromBody] UpdateSchedulableResourceRequest request,
                              CancellationToken ct = default)
                              {
                              var command = new UpdateSchedulableResourceCommand(
                              id,
                              request.Name,
                              request.Description,
                              request.ParentSchedulableResourceId,
                              request.IsComposite,
                              request.NamedUnitLabel,
                              request.UnitCount,
                              request.AllocationMode,
                              request.MaxConcurrentUsage
                              );

                              var result = await _mediator.Send(command, ct);

                              if (!result.IsSuccess)
                              {
                              return result.Error.Type switch
                              {
                              ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                              ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                              _ => BadRequest(new { error = result.Error.Message }),
                              };
                              }

                              return NoContent();
                              }

                              /// <summary>
                                    /// Delete a schedulableResource (soft delete)
                                    /// </summary>
                              [HttpDelete("{id}")]
                              [PermissionRequired("schedulable-resources.delete")]
                              [ProducesResponseType(StatusCodes.Status204NoContent)]
                              [ProducesResponseType(StatusCodes.Status404NotFound)]
                              public async Task<IActionResult> DeleteSchedulableResource(string id, CancellationToken ct =
                                    default)
                                    {
                                    var command = new DeleteSchedulableResourceCommand(id);
                                    var result = await _mediator.Send(command, ct);

                                    return result.IsSuccess
                                    ? NoContent()
                                    : NotFound(new { error = result.Error.Message });
                                    }

    /// <summary>Get the full publication checklist for a schedulable resource.</summary>
    [HttpGet("{id}/publication-checklist")]
    [PermissionRequired("schedulable-resources.view")]
    [ProducesResponseType(typeof(PublicationChecklistReport), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPublicationChecklist(string id, CancellationToken ct = default)
    {
        var query = new GetSchedulableResourcePublicationChecklistQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Publish a schedulable resource for operational scheduling.</summary>
    [HttpPost("{id}/publish")]
    [PermissionRequired("schedulable-resources.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PublishSchedulableResource(string id, CancellationToken ct = default)
    {
        var command = new PublishSchedulableResourceCommand(id);
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }
}
