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
      /// Certification management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[Authorize]
[EnableRateLimiting("per-user")]
public class CertificationsController : ControllerBase
{
private readonly ISender _mediator;

public CertificationsController(ISender mediator)
{
_mediator = mediator;
}

/// <summary>
      /// Get paginated list of certifications
      /// </summary>
[HttpGet]
[PermissionRequired("certifications.view")]
public async Task<IActionResult> GetAll(
      [FromQuery] int page = 1,
      [FromQuery] int pageSize = 20,
      [FromQuery] string? search = null,
      CancellationToken ct = default)
      {
      // P5.3: Cap pageSize to prevent abuse
      pageSize = Math.Min(pageSize, 100);

      var query = new GetCertificationsQuery(page, pageSize, search);
      var result = await _mediator.Send(query, ct);

      return result.IsSuccess
      ? Ok(result.Value)
      : BadRequest(new { error = result.Error.Message });
      }

      /// <summary>
            /// Get certification by ID
            /// </summary>
      [HttpGet("{id}")]
      [PermissionRequired("certifications.view")]
      public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
            {
            var query = new GetCertificationByIdQuery(id);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Create a new certification
                  /// </summary>
            [HttpPost]
            [PermissionRequired("certifications.create")]
            public async Task<IActionResult> Create(
                  [FromBody] CreateCertificationRequest request,
                  CancellationToken ct = default)
                  {
                  var command = new CreateCertificationCommand(
                  request.StaffMemberId,
                  request.Name,
                  request.Issuer,
                  request.IssuedOn,
                  request.ExpiresOn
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
                        /// Update an existing certification
                        /// </summary>
                  [HttpPut("{id}")]
                  [PermissionRequired("certifications.update")]
                  public async Task<IActionResult> Update(
                        string id,
                        [FromBody] UpdateCertificationRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new UpdateCertificationCommand(
                        id,
                        request.StaffMemberId,
                        request.Name,
                        request.Issuer,
                        request.IssuedOn,
                        request.ExpiresOn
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
                              /// Delete a certification (soft delete)
                              /// </summary>
                        [HttpDelete("{id}")]
                        [PermissionRequired("certifications.delete")]
                        public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
                              {
                              var command = new DeleteCertificationCommand(id);
                              var result = await _mediator.Send(command, ct);

                              return result.IsSuccess
                              ? NoContent()
                              : NotFound(new { error = result.Error.Message });
                              }
                              }
