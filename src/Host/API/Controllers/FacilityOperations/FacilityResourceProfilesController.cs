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
      /// FacilityResourceProfile management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("FacilityOperations")]
[Authorize]
[EnableRateLimiting("per-user")]
public class FacilityResourceProfilesController : ControllerBase
{
private readonly ISender _mediator;

public FacilityResourceProfilesController(ISender mediator)
{
_mediator = mediator;
}

/// <summary>
      /// Get paginated list of facilityResourceProfiles
      /// </summary>
[HttpGet]
[PermissionRequired("facility-resource-profiles.view")]
public async Task<IActionResult> GetAll(
      [FromQuery] int page = 1,
      [FromQuery] int pageSize = 20,
      [FromQuery] string? search = null,
      CancellationToken ct = default)
      {
      // P5.3: Cap pageSize to prevent abuse
      pageSize = Math.Min(pageSize, 100);

      var query = new GetFacilityResourceProfilesQuery(page, pageSize, search);
      var result = await _mediator.Send(query, ct);

      return result.IsSuccess
      ? Ok(result.Value)
      : BadRequest(new { error = result.Error.Message });
      }

      /// <summary>
            /// Get facilityResourceProfile by ID
            /// </summary>
      [HttpGet("{id}")]
      [PermissionRequired("facility-resource-profiles.view")]
      public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
            {
            var query = new GetFacilityResourceProfileByIdQuery(id);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Create a new facilityResourceProfile
                  /// </summary>
            [HttpPost]
            [PermissionRequired("facility-resource-profiles.create")]
            public async Task<IActionResult> Create(
                  [FromBody] CreateFacilityResourceProfileRequest request,
                  CancellationToken ct = default)
                  {
                  var command = new CreateFacilityResourceProfileCommand(
                  request.FacilityId,
                  request.Code,
                  request.Name,
                  request.Description,
                  request.ResourceKindCode,
                  request.TimeZoneId,
                  request.Days,
                  request.OpensAt,
                  request.ClosesAt,
                  request.SetupBufferMinutes,
                  request.CleanupBufferMinutes,
                  request.UsageTypes ?? Array.Empty<UsageTypeInput>()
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
                        /// Update an existing facilityResourceProfile
                        /// </summary>
                  [HttpPut("{id}")]
                  [PermissionRequired("facility-resource-profiles.update")]
                  public async Task<IActionResult> Update(
                        string id,
                        [FromBody] UpdateFacilityResourceProfileRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new UpdateFacilityResourceProfileCommand(
                        id,
                        request.Code,
                        request.Name,
                        request.Description,
                        request.ResourceKindCode,
                        request.TimeZoneId,
                        request.Days,
                        request.OpensAt,
                        request.ClosesAt,
                        request.SetupBufferMinutes,
                        request.CleanupBufferMinutes,
                        request.UsageTypes ?? Array.Empty<UsageTypeInput>()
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
                              /// Delete a facilityResourceProfile (soft delete)
                              /// </summary>
                        [HttpDelete("{id}")]
                        [PermissionRequired("facility-resource-profiles.delete")]
                        public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
                              {
                              var command = new DeleteFacilityResourceProfileCommand(id);
                              var result = await _mediator.Send(command, ct);

                              return result.IsSuccess
                              ? NoContent()
                              : NotFound(new { error = result.Error.Message });
                              }
                              }
