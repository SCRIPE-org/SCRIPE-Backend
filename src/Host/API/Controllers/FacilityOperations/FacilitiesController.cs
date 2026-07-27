using Asp.Versioning;
using Core.Application.Common;
using Core.Application.Authorization;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using FacilityOperations.Application.Commands;
using FacilityOperations.Application.DTOs;
using FacilityOperations.Application.Queries;

namespace API.Controllers;

/// <summary>
      /// Facility management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("FacilityOperations")]
[Authorize]
[EnableRateLimiting("per-user")]
public class FacilitiesController : ControllerBase
{
private readonly ISender _mediator;

public FacilitiesController(ISender mediator)
{
_mediator = mediator;
}

/// <summary>
      /// Get paginated list of facilities
      /// </summary>
[HttpGet]
[PermissionRequired("facilities.view")]
public async Task<IActionResult> GetAll(
      [FromQuery] int page = 1,
      [FromQuery] int pageSize = 20,
      [FromQuery] string? search = null,
      CancellationToken ct = default)
      {
      // P5.3: Cap pageSize to prevent abuse
      pageSize = Math.Min(pageSize, 100);

      var query = new GetFacilitiesQuery(page, pageSize, search);
      var result = await _mediator.Send(query, ct);

      return result.IsSuccess
      ? Ok(result.Value)
      : BadRequest(new { error = result.Error.Message });
      }

      /// <summary>
            /// Get facility by ID
            /// </summary>
      [HttpGet("{id}")]
      [PermissionRequired("facilities.view")]
      public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
            {
            var query = new GetFacilityByIdQuery(id);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Create a new facility
                  /// </summary>
            [HttpPost]
            [PermissionRequired("facilities.create")]
            public async Task<IActionResult> Create(
                  [FromBody] CreateFacilityRequest request,
                  CancellationToken ct = default)
                  {
                  var command = new CreateFacilityCommand(
                  request.VenueProfileId,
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
                  _ => BadRequest(new { error = result.Error.Message })
                  };
                  }

                  return CreatedAtAction(nameof(GetById), new { id = result.Value }, result.Value);
                  }

                  /// <summary>
                        /// Update an existing facility
                        /// </summary>
                  [HttpPut("{id}")]
                  [PermissionRequired("facilities.update")]
                  public async Task<IActionResult> Update(
                        string id,
                        [FromBody] UpdateFacilityRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new UpdateFacilityCommand(
                        id,
                        request.Code,
                        request.Name,
                        request.Description
                        );
                        var result = await _mediator.Send(command, ct);

                        if (!result.IsSuccess)
                        {
                        return result.Error.Type switch
                        {
                        ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                        ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                        _ => BadRequest(new { error = result.Error.Message })
                        };
                        }

                        return NoContent();
                        }

                        /// <summary>
                              /// Delete a facility (soft delete)
                              /// </summary>
                        [HttpDelete("{id}")]
                        [PermissionRequired("facilities.delete")]
                        public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
                              {
                              var command = new DeleteFacilityCommand(id);
                              var result = await _mediator.Send(command, ct);

                              return result.IsSuccess
                              ? NoContent()
                              : NotFound(new { error = result.Error.Message });
                              }
                              }
