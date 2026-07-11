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
      /// LegalEntity management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("OrganizationCore")]
[Authorize]
[EnableRateLimiting("per-user")]
public class LegalEntitiesController : ControllerBase
{
private readonly ISender _mediator;

public LegalEntitiesController(ISender mediator)
{
_mediator = mediator;
}

/// <summary>
      /// Get paginated list of legalEntities
      /// </summary>
[HttpGet]
[PermissionRequired("legal-entities.view")]
public async Task<IActionResult> GetAll(
      [FromQuery] int page = 1,
      [FromQuery] int pageSize = 20,
      [FromQuery] string? search = null,
      CancellationToken ct = default)
      {
      // P5.3: Cap pageSize to prevent abuse
      pageSize = Math.Min(pageSize, 100);

      var query = new GetLegalEntitiesQuery(page, pageSize, search);
      var result = await _mediator.Send(query, ct);

      return result.IsSuccess
      ? Ok(result.Value)
      : BadRequest(new { error = result.Error.Message });
      }

      /// <summary>
            /// Get legalEntity by ID
            /// </summary>
      [HttpGet("{id}")]
      [PermissionRequired("legal-entities.view")]
      public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
            {
            var query = new GetLegalEntityByIdQuery(id);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Create a new legalEntity
                  /// </summary>
            [HttpPost]
            [PermissionRequired("legal-entities.create")]
            public async Task<IActionResult> Create(
                  [FromBody] CreateLegalEntityRequest request,
                  CancellationToken ct = default)
                  {
                  var command = new CreateLegalEntityCommand(
                  request.Name,
                  request.RegistrationNumber,
                  request.Country,
                  request.DefaultTimeZone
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
                        /// Update an existing legalEntity
                        /// </summary>
                  [HttpPut("{id}")]
                  [PermissionRequired("legal-entities.update")]
                  public async Task<IActionResult> Update(
                        string id,
                        [FromBody] UpdateLegalEntityRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new UpdateLegalEntityCommand(
                        id,
                        request.Name,
                        request.RegistrationNumber,
                        request.Country,
                        request.DefaultTimeZone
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
                              /// Delete a legalEntity (soft delete)
                              /// </summary>
                        [HttpDelete("{id}")]
                        [PermissionRequired("legal-entities.delete")]
                        public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
                              {
                              var command = new DeleteLegalEntityCommand(id);
                              var result = await _mediator.Send(command, ct);

                              return result.IsSuccess
                              ? NoContent()
                              : NotFound(new { error = result.Error.Message });
                              }
                              }
