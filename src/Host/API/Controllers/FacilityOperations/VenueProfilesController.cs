using Asp.Versioning;
using Core.Application.Common;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using FacilityOperations.Application.Commands;
using FacilityOperations.Application.DTOs;
using FacilityOperations.Application.Queries;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
      /// VenueProfile management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("FacilityOperations")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class VenueProfilesController : ControllerBase
{
private readonly ISender _mediator;

public VenueProfilesController(ISender mediator)
{
_mediator = mediator;
}

/// <summary>
      /// Get paginated list of venueProfiles
      /// </summary>
[HttpGet]
[PermissionRequired("venue-profiles.view")]
[ProducesResponseType(typeof(PagedResult<VenueProfileListResponse>), StatusCodes.Status200OK)]
      public async Task<IActionResult> GetVenueProfiles(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? search = null,
            CancellationToken ct = default)
            {
            // P5.3: Cap pageSize to prevent abuse
            pageSize = Math.Min(pageSize, 100);

            var query = new GetVenueProfilesQuery(page, pageSize, search);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Get venueProfile by ID
                  /// </summary>
            [HttpGet("{id}")]
            [PermissionRequired("venue-profiles.view")]
            [ProducesResponseType(typeof(VenueProfileResponse), StatusCodes.Status200OK)]
            [ProducesResponseType(StatusCodes.Status404NotFound)]
            public async Task<IActionResult> GetVenueProfile(string id, CancellationToken ct = default)
                  {
                  var query = new GetVenueProfileByIdQuery(id);
                  var result = await _mediator.Send(query, ct);

                  return result.IsSuccess
                  ? Ok(result.Value)
                  : NotFound(new { error = result.Error.Message });
                  }

                  /// <summary>
                        /// Create a new venueProfile
                        /// </summary>
                  [HttpPost]
                  [PermissionRequired("venue-profiles.create")]
                  [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
                  [ProducesResponseType(StatusCodes.Status400BadRequest)]
                  [ProducesResponseType(StatusCodes.Status409Conflict)]
                  public async Task<IActionResult> CreateVenueProfile(
                        [FromBody] CreateVenueProfileRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new CreateVenueProfileCommand(
                        request.SiteId,
                        request.Code,
                        request.Name,
                        request.Description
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

                        return Created($"/api/v1/venue-profiles/{result.Value}", new { id = result.Value });
                        }

                        /// <summary>
                              /// Update a venueProfile
                              /// </summary>
                        [HttpPut("{id}")]
                        [PermissionRequired("venue-profiles.update")]
                        [ProducesResponseType(StatusCodes.Status204NoContent)]
                        [ProducesResponseType(StatusCodes.Status404NotFound)]
                        public async Task<IActionResult> UpdateVenueProfile(
                              string id,
                              [FromBody] UpdateVenueProfileRequest request,
                              CancellationToken ct = default)
                              {
                              var command = new UpdateVenueProfileCommand(
                              id,
                              request.Code,
                              request.Name,
                              request.Description,
                              request.IsActive ?? true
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
                                    /// Delete a venueProfile (soft delete)
                                    /// </summary>
                              [HttpDelete("{id}")]
                              [PermissionRequired("venue-profiles.delete")]
                              [ProducesResponseType(StatusCodes.Status204NoContent)]
                              [ProducesResponseType(StatusCodes.Status404NotFound)]
                              public async Task<IActionResult> DeleteVenueProfile(string id, CancellationToken ct =
                                    default)
                                    {
                                    var command = new DeleteVenueProfileCommand(id);
                                    var result = await _mediator.Send(command, ct);

                                    return result.IsSuccess
                                    ? NoContent()
                                    : NotFound(new { error = result.Error.Message });
                                    }
                                    }
