using Asp.Versioning;
using Core.Application.Common;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Application.Queries;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
      /// CustomField management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("CustomFields")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class CustomFieldsController : ControllerBase
{
private readonly ISender _mediator;

public CustomFieldsController(ISender mediator)
{
_mediator = mediator;
}

/// <summary>
      /// Get paginated list of customFields
      /// </summary>
[HttpGet]
[PermissionRequired("custom-fields.view")]
[ProducesResponseType(typeof(PagedResult<CustomFieldListResponse>), StatusCodes.Status200OK)]
      public async Task<IActionResult> GetCustomFields(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? search = null,
            [FromQuery] string? entityTypeKey = null,
            CancellationToken ct = default)
            {
            // P5.3: Cap pageSize to prevent abuse
            pageSize = Math.Min(pageSize, 100);

            var query = new GetCustomFieldsQuery(page, pageSize, search, entityTypeKey);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Get customField by ID
                  /// </summary>
            [HttpGet("{id}")]
            [PermissionRequired("custom-fields.view")]
            [ProducesResponseType(typeof(CustomFieldResponse), StatusCodes.Status200OK)]
            [ProducesResponseType(StatusCodes.Status404NotFound)]
            public async Task<IActionResult> GetCustomField(string id, CancellationToken ct = default)
                  {
                  var query = new GetCustomFieldByIdQuery(id);
                  var result = await _mediator.Send(query, ct);

                  return result.IsSuccess
                  ? Ok(result.Value)
                  : NotFound(new { error = result.Error.Message });
                  }

                  /// <summary>
                        /// Create a new customField
                        /// </summary>
                  [HttpPost]
                  [PermissionRequired("custom-fields.create")]
                  [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
                  [ProducesResponseType(StatusCodes.Status400BadRequest)]
                  [ProducesResponseType(StatusCodes.Status409Conflict)]
                  public async Task<IActionResult> CreateCustomField(
                        [FromBody] CreateCustomFieldRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new CreateCustomFieldCommand(
                        request.EntityTypeKey,
                        request.Key,
                        request.LabelEn,
                        request.LabelAr,
                        request.ValueType,
                        request.IsRequired,
                        request.Options,
                        request.SortOrder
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

                        return Created($"/api/v1/custom-fields/{result.Value}", new { id = result.Value });
                        }

                        /// <summary>
                              /// Update a customField
                              /// </summary>
                        [HttpPut("{id}")]
                        [PermissionRequired("custom-fields.update")]
                        [ProducesResponseType(StatusCodes.Status204NoContent)]
                        [ProducesResponseType(StatusCodes.Status404NotFound)]
                        public async Task<IActionResult> UpdateCustomField(
                              string id,
                              [FromBody] UpdateCustomFieldRequest request,
                              CancellationToken ct = default)
                              {
                              var command = new UpdateCustomFieldCommand(
                              id,
                              request.LabelEn,
                              request.LabelAr,
                              request.IsRequired,
                              request.Options,
                              request.SortOrder,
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
                                    /// Delete a customField (soft delete)
                                    /// </summary>
                              [HttpDelete("{id}")]
                              [PermissionRequired("custom-fields.delete")]
                              [ProducesResponseType(StatusCodes.Status204NoContent)]
                              [ProducesResponseType(StatusCodes.Status404NotFound)]
                              public async Task<IActionResult> DeleteCustomField(string id, CancellationToken ct =
                                    default)
                                    {
                                    var command = new DeleteCustomFieldCommand(id);
                                    var result = await _mediator.Send(command, ct);

                                    return result.IsSuccess
                                    ? NoContent()
                                    : NotFound(new { error = result.Error.Message });
                                    }
                                    }
