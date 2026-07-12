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
      /// EmploymentRecord management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[Authorize]
[EnableRateLimiting("per-user")]
public class EmploymentRecordsController : ControllerBase
{
private readonly ISender _mediator;

public EmploymentRecordsController(ISender mediator)
{
_mediator = mediator;
}

/// <summary>
      /// Get paginated list of employmentRecords
      /// </summary>
[HttpGet]
[PermissionRequired("employment-records.view")]
public async Task<IActionResult> GetAll(
      [FromQuery] int page = 1,
      [FromQuery] int pageSize = 20,
      [FromQuery] string? search = null,
      CancellationToken ct = default)
      {
      // P5.3: Cap pageSize to prevent abuse
      pageSize = Math.Min(pageSize, 100);

      var query = new GetEmploymentRecordsQuery(page, pageSize, search);
      var result = await _mediator.Send(query, ct);

      return result.IsSuccess
      ? Ok(result.Value)
      : BadRequest(new { error = result.Error.Message });
      }

      /// <summary>
            /// Get employmentRecord by ID
            /// </summary>
      [HttpGet("{id}")]
      [PermissionRequired("employment-records.view")]
      public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
            {
            var query = new GetEmploymentRecordByIdQuery(id);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Create a new employmentRecord
                  /// </summary>
            [HttpPost]
            [PermissionRequired("employment-records.create")]
            public async Task<IActionResult> Create(
                  [FromBody] CreateEmploymentRecordRequest request,
                  CancellationToken ct = default)
                  {
                  var command = new CreateEmploymentRecordCommand(
                  request.StaffMemberId,
                  request.EmploymentType,
                  request.StartDate,
                  request.EndDate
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
                        /// Update an existing employmentRecord
                        /// </summary>
                  [HttpPut("{id}")]
                  [PermissionRequired("employment-records.update")]
                  public async Task<IActionResult> Update(
                        string id,
                        [FromBody] UpdateEmploymentRecordRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new UpdateEmploymentRecordCommand(
                        id,
                        request.StaffMemberId,
                        request.EmploymentType,
                        request.StartDate,
                        request.EndDate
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
                              /// Delete a employmentRecord (soft delete)
                              /// </summary>
                        [HttpDelete("{id}")]
                        [PermissionRequired("employment-records.delete")]
                        public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
                              {
                              var command = new DeleteEmploymentRecordCommand(id);
                              var result = await _mediator.Send(command, ct);

                              return result.IsSuccess
                              ? NoContent()
                              : NotFound(new { error = result.Error.Message });
                              }
                              }
