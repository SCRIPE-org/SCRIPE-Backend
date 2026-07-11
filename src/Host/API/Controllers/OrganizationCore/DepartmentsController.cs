using Asp.Versioning;
using Core.Application.Common;
using Core.Application.Authorization;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OrganizationCore.Application.Commands;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Application.Queries;

namespace API.Controllers;

/// <summary>
      /// Department management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("OrganizationCore")]
[Authorize]
[EnableRateLimiting("per-user")]
public class DepartmentsController : ControllerBase
{
private readonly ISender _mediator;

public DepartmentsController(ISender mediator)
{
_mediator = mediator;
}

/// <summary>
      /// Get paginated list of departments
      /// </summary>
[HttpGet]
[PermissionRequired("departments.view")]
public async Task<IActionResult> GetAll(
      [FromQuery] int page = 1,
      [FromQuery] int pageSize = 20,
      [FromQuery] string? search = null,
      CancellationToken ct = default)
      {
      // P5.3: Cap pageSize to prevent abuse
      pageSize = Math.Min(pageSize, 100);

      var query = new GetDepartmentsQuery(page, pageSize, search);
      var result = await _mediator.Send(query, ct);

      return result.IsSuccess
      ? Ok(result.Value)
      : BadRequest(new { error = result.Error.Message });
      }

      /// <summary>
            /// Get department by ID
            /// </summary>
      [HttpGet("{id}")]
      [PermissionRequired("departments.view")]
      public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
            {
            var query = new GetDepartmentByIdQuery(id);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Create a new department
                  /// </summary>
            [HttpPost]
            [PermissionRequired("departments.create")]
            public async Task<IActionResult> Create(
                  [FromBody] CreateDepartmentRequest request,
                  CancellationToken ct = default)
                  {
                  var command = new CreateDepartmentCommand(
                  request.Name,
                  request.BranchId,
                  request.ParentDepartmentId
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
                        /// Update an existing department
                        /// </summary>
                  [HttpPut("{id}")]
                  [PermissionRequired("departments.update")]
                  public async Task<IActionResult> Update(
                        string id,
                        [FromBody] UpdateDepartmentRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new UpdateDepartmentCommand(
                        id,
                        request.Name,
                        request.BranchId,
                        request.ParentDepartmentId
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
                              /// Delete a department (soft delete)
                              /// </summary>
                        [HttpDelete("{id}")]
                        [PermissionRequired("departments.delete")]
                        public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
                              {
                              var command = new DeleteDepartmentCommand(id);
                              var result = await _mediator.Send(command, ct);

                              return result.IsSuccess
                              ? NoContent()
                              : NotFound(new { error = result.Error.Message });
                              }
                              }
