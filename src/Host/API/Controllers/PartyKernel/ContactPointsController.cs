using Asp.Versioning;
using Core.Application.Common;
using Core.Application.Authorization;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PartyKernel.Application.Commands;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Queries;

namespace API.Controllers;

/// <summary>
      /// ContactPoint management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("PartyKernel")]
[Authorize]
[EnableRateLimiting("per-user")]
public class ContactPointsController : ControllerBase
{
private readonly ISender _mediator;

public ContactPointsController(ISender mediator)
{
_mediator = mediator;
}

/// <summary>
      /// Get paginated list of contactPoints
      /// </summary>
[HttpGet]
[PermissionRequired("contact-points.view")]
public async Task<IActionResult> GetAll(
      [FromQuery] int page = 1,
      [FromQuery] int pageSize = 20,
      [FromQuery] string? search = null,
      CancellationToken ct = default)
      {
      // P5.3: Cap pageSize to prevent abuse
      pageSize = Math.Min(pageSize, 100);

      var query = new GetContactPointsQuery(page, pageSize, search);
      var result = await _mediator.Send(query, ct);

      return result.IsSuccess
      ? Ok(result.Value)
      : BadRequest(new { error = result.Error.Message });
      }

      /// <summary>
            /// Get contactPoint by ID
            /// </summary>
      [HttpGet("{id}")]
      [PermissionRequired("contact-points.view")]
      public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
            {
            var query = new GetContactPointByIdQuery(id);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Create a new contactPoint
                  /// </summary>
            [HttpPost]
            [PermissionRequired("contact-points.create")]
            public async Task<IActionResult> Create(
                  [FromBody] CreateContactPointRequest request,
                  CancellationToken ct = default)
                  {
                  var command = new CreateContactPointCommand(
                  request.PartyId,
                  request.Type,
                  request.Value,
                  request.IsPrimary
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
                        /// Update an existing contactPoint
                        /// </summary>
                  [HttpPut("{id}")]
                  [PermissionRequired("contact-points.update")]
                  public async Task<IActionResult> Update(
                        string id,
                        [FromBody] UpdateContactPointRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new UpdateContactPointCommand(
                        id,
                        request.PartyId,
                        request.Type,
                        request.Value,
                        request.IsPrimary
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
                              /// Delete a contactPoint (soft delete)
                              /// </summary>
                        [HttpDelete("{id}")]
                        [PermissionRequired("contact-points.delete")]
                        public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
                              {
                              var command = new DeleteContactPointCommand(id);
                              var result = await _mediator.Send(command, ct);

                              return result.IsSuccess
                              ? NoContent()
                              : NotFound(new { error = result.Error.Message });
                              }
                              }
