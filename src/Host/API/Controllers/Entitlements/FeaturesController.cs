using Asp.Versioning;
using Core.Application.Common;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
      /// Feature management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Entitlements")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class FeaturesController : ControllerBase
{
private readonly IMediator _mediator;

public FeaturesController(IMediator mediator)
{
_mediator = mediator;
}

/// <summary>
      /// Get paginated list of features
      /// </summary>
[HttpGet]
[PermissionRequired("features.view")]
[ProducesResponseType(typeof(PagedResult<FeatureListResponse>), StatusCodes.Status200OK)]
      public async Task<IActionResult> GetFeatures(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? search = null,
            CancellationToken ct = default)
            {
            // P5.3: Cap pageSize to prevent abuse
            pageSize = Math.Min(pageSize, 100);

            var query = new GetFeaturesQuery(page, pageSize, search);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Get feature by ID
                  /// </summary>
            [HttpGet("{id}")]
            [PermissionRequired("features.view")]
            [ProducesResponseType(typeof(FeatureResponse), StatusCodes.Status200OK)]
            [ProducesResponseType(StatusCodes.Status404NotFound)]
            public async Task<IActionResult> GetFeature(string id, CancellationToken ct = default)
                  {
                  var query = new GetFeatureByIdQuery(id);
                  var result = await _mediator.Send(query, ct);

                  return result.IsSuccess
                  ? Ok(result.Value)
                  : NotFound(new { error = result.Error.Message });
                  }

                  /// <summary>
                        /// Create a new feature
                        /// </summary>
                  [HttpPost]
                  [PermissionRequired("features.create")]
                  [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
                  [ProducesResponseType(StatusCodes.Status400BadRequest)]
                  [ProducesResponseType(StatusCodes.Status409Conflict)]
                  public async Task<IActionResult> CreateFeature(
                        [FromBody] CreateFeatureRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new CreateFeatureCommand(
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

                        return Created($"/api/v1/features/{result.Value}", new { id = result.Value });
                        }

                        /// <summary>
                              /// Update a feature
                              /// </summary>
                        [HttpPut("{id}")]
                        [PermissionRequired("features.update")]
                        [ProducesResponseType(StatusCodes.Status204NoContent)]
                        [ProducesResponseType(StatusCodes.Status404NotFound)]
                        public async Task<IActionResult> UpdateFeature(
                              string id,
                              [FromBody] UpdateFeatureRequest request,
                              CancellationToken ct = default)
                              {
                              var command = new UpdateFeatureCommand(
                              id,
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
                                    /// Delete a feature (soft delete)
                                    /// </summary>
                              [HttpDelete("{id}")]
                              [PermissionRequired("features.delete")]
                              [ProducesResponseType(StatusCodes.Status204NoContent)]
                              [ProducesResponseType(StatusCodes.Status404NotFound)]
                              public async Task<IActionResult> DeleteFeature(string id, CancellationToken ct =
                                    default)
                                    {
                                    var command = new DeleteFeatureCommand(id);
                                    var result = await _mediator.Send(command, ct);

                                    return result.IsSuccess
                                    ? NoContent()
                                    : NotFound(new { error = result.Error.Message });
                                    }
                                    }