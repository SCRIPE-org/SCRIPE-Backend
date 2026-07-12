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
      /// Qualification management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[Authorize]
[EnableRateLimiting("per-user")]
public class QualificationsController : ControllerBase
{
private readonly ISender _mediator;

public QualificationsController(ISender mediator)
{
_mediator = mediator;
}

/// <summary>
      /// Get paginated list of qualifications
      /// </summary>
[HttpGet]
[PermissionRequired("qualifications.view")]
public async Task<IActionResult> GetAll(
      [FromQuery] int page = 1,
      [FromQuery] int pageSize = 20,
      [FromQuery] string? search = null,
      CancellationToken ct = default)
      {
      // P5.3: Cap pageSize to prevent abuse
      pageSize = Math.Min(pageSize, 100);

      var query = new GetQualificationsQuery(page, pageSize, search);
      var result = await _mediator.Send(query, ct);

      return result.IsSuccess
      ? Ok(result.Value)
      : BadRequest(new { error = result.Error.Message });
      }

      /// <summary>
            /// Get qualification by ID
            /// </summary>
      [HttpGet("{id}")]
      [PermissionRequired("qualifications.view")]
      public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
            {
            var query = new GetQualificationByIdQuery(id);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Create a new qualification
                  /// </summary>
            [HttpPost]
            [PermissionRequired("qualifications.create")]
            public async Task<IActionResult> Create(
                  [FromBody] CreateQualificationRequest request,
                  CancellationToken ct = default)
                  {
                  var command = new CreateQualificationCommand(
                  request.StaffMemberId,
                  request.Title,
                  request.Institution,
                  request.AwardedOn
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
                        /// Update an existing qualification
                        /// </summary>
                  [HttpPut("{id}")]
                  [PermissionRequired("qualifications.update")]
                  public async Task<IActionResult> Update(
                        string id,
                        [FromBody] UpdateQualificationRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new UpdateQualificationCommand(
                        id,
                        request.StaffMemberId,
                        request.Title,
                        request.Institution,
                        request.AwardedOn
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
                              /// Delete a qualification (soft delete)
                              /// </summary>
                        [HttpDelete("{id}")]
                        [PermissionRequired("qualifications.delete")]
                        public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
                              {
                              var command = new DeleteQualificationCommand(id);
                              var result = await _mediator.Send(command, ct);

                              return result.IsSuccess
                              ? NoContent()
                              : NotFound(new { error = result.Error.Message });
                              }
                              }
