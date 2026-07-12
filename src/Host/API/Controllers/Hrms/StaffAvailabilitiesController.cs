using Asp.Versioning;
using Core.Application.Common;
using Core.Application.Authorization;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;

namespace API.Controllers;

/// <summary>
      /// StaffAvailability management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[Authorize]
[EnableRateLimiting("per-user")]
public class StaffAvailabilitiesController : ControllerBase
{
private readonly ISender _mediator;

public StaffAvailabilitiesController(ISender mediator)
{
_mediator = mediator;
}

/// <summary>
      /// Get paginated list of staffAvailabilities
      /// </summary>
[HttpGet]
[PermissionRequired("staff-availabilities.view")]
public async Task<IActionResult> GetAll(
      [FromQuery] int page = 1,
      [FromQuery] int pageSize = 20,
      [FromQuery] string? search = null,
      CancellationToken ct = default)
      {
      // P5.3: Cap pageSize to prevent abuse
      pageSize = Math.Min(pageSize, 100);

      var query = new GetStaffAvailabilitiesQuery(page, pageSize, search);
      var result = await _mediator.Send(query, ct);

      return result.IsSuccess
      ? Ok(result.Value)
      : BadRequest(new { error = result.Error.Message });
      }

      /// <summary>
            /// Get staffAvailability by ID
            /// </summary>
      [HttpGet("{id}")]
      [PermissionRequired("staff-availabilities.view")]
      public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
            {
            var query = new GetStaffAvailabilityByIdQuery(id);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Create a new staffAvailability
                  /// </summary>
            [HttpPost]
            [PermissionRequired("staff-availabilities.create")]
            public async Task<IActionResult> Create(
                  [FromBody] CreateStaffAvailabilityRequest request,
                  CancellationToken ct = default)
                  {
                  var command = new CreateStaffAvailabilityCommand(
                  request.StaffMemberId,
                  request.DayOfWeek,
                  request.StartTime,
                  request.EndTime,
                  request.IsAvailable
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
                        /// Update an existing staffAvailability
                        /// </summary>
                  [HttpPut("{id}")]
                  [PermissionRequired("staff-availabilities.update")]
                  public async Task<IActionResult> Update(
                        string id,
                        [FromBody] UpdateStaffAvailabilityRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new UpdateStaffAvailabilityCommand(
                        id,
                        request.StaffMemberId,
                        request.DayOfWeek,
                        request.StartTime,
                        request.EndTime,
                        request.IsAvailable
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
                              /// Delete a staffAvailability (soft delete)
                              /// </summary>
                        [HttpDelete("{id}")]
                        [PermissionRequired("staff-availabilities.delete")]
                        public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
                              {
                              var command = new DeleteStaffAvailabilityCommand(id);
                              var result = await _mediator.Send(command, ct);

                              return result.IsSuccess
                              ? NoContent()
                              : NotFound(new { error = result.Error.Message });
                              }
                              }
