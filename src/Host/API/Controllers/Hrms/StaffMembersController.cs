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
      /// StaffMember management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[Authorize]
[EnableRateLimiting("per-user")]
public class StaffMembersController : ControllerBase
{
private readonly ISender _mediator;

public StaffMembersController(ISender mediator)
{
_mediator = mediator;
}

/// <summary>
      /// Get paginated list of staffMembers
      /// </summary>
[HttpGet]
[PermissionRequired("staff-members.view")]
public async Task<IActionResult> GetAll(
      [FromQuery] int page = 1,
      [FromQuery] int pageSize = 20,
      [FromQuery] string? search = null,
      CancellationToken ct = default)
      {
      // P5.3: Cap pageSize to prevent abuse
      pageSize = Math.Min(pageSize, 100);

      var query = new GetStaffMembersQuery(page, pageSize, search);
      var result = await _mediator.Send(query, ct);

      return result.IsSuccess
      ? Ok(result.Value)
      : BadRequest(new { error = result.Error.Message });
      }

      /// <summary>
            /// Get staffMember by ID
            /// </summary>
      [HttpGet("{id}")]
      [PermissionRequired("staff-members.view")]
      public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
            {
            var query = new GetStaffMemberByIdQuery(id);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Create a new staffMember
                  /// </summary>
            [HttpPost]
            [PermissionRequired("staff-members.create")]
            public async Task<IActionResult> Create(
                  [FromBody] CreateStaffMemberRequest request,
                  CancellationToken ct = default)
                  {
                  var command = new CreateStaffMemberCommand(
                  request.IdentityUserId,
                  request.FirstName,
                  request.LastName,
                  request.Email,
                  request.JobTitle,
                  request.IsActive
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
                        /// Update an existing staffMember
                        /// </summary>
                  [HttpPut("{id}")]
                  [PermissionRequired("staff-members.update")]
                  public async Task<IActionResult> Update(
                        string id,
                        [FromBody] UpdateStaffMemberRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new UpdateStaffMemberCommand(
                        id,
                        request.IdentityUserId,
                        request.FirstName,
                        request.LastName,
                        request.Email,
                        request.JobTitle,
                        request.IsActive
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
                              /// Delete a staffMember (soft delete)
                              /// </summary>
                        [HttpDelete("{id}")]
                        [PermissionRequired("staff-members.delete")]
                        public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
                              {
                              var command = new DeleteStaffMemberCommand(id);
                              var result = await _mediator.Send(command, ct);

                              return result.IsSuccess
                              ? NoContent()
                              : NotFound(new { error = result.Error.Message });
                              }
                              }
