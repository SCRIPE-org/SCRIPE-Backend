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
      /// PartyOrganization management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("PartyKernel")]
[Authorize]
[EnableRateLimiting("per-user")]
public class PartyOrganizationsController : ControllerBase
{
private readonly ISender _mediator;

public PartyOrganizationsController(ISender mediator)
{
_mediator = mediator;
}

/// <summary>
      /// Get paginated list of partyOrganizations
      /// </summary>
[HttpGet]
[PermissionRequired("party-organizations.view")]
public async Task<IActionResult> GetAll(
      [FromQuery] int page = 1,
      [FromQuery] int pageSize = 20,
      [FromQuery] string? search = null,
      CancellationToken ct = default)
      {
      // P5.3: Cap pageSize to prevent abuse
      pageSize = Math.Min(pageSize, 100);

      var query = new GetPartyOrganizationsQuery(page, pageSize, search);
      var result = await _mediator.Send(query, ct);

      return result.IsSuccess
      ? Ok(result.Value)
      : BadRequest(new { error = result.Error.Message });
      }

      /// <summary>
            /// Get partyOrganization by ID
            /// </summary>
      [HttpGet("{id}")]
      [PermissionRequired("party-organizations.view")]
      public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
            {
            var query = new GetPartyOrganizationByIdQuery(id);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Create a new partyOrganization
                  /// </summary>
            [HttpPost]
            [PermissionRequired("party-organizations.create")]
            public async Task<IActionResult> Create(
                  [FromBody] CreatePartyOrganizationRequest request,
                  CancellationToken ct = default)
                  {
                  var command = new CreatePartyOrganizationCommand(
                  request.PartyId,
                  request.LegalName,
                  request.TaxId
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
                        /// Update an existing partyOrganization
                        /// </summary>
                  [HttpPut("{id}")]
                  [PermissionRequired("party-organizations.update")]
                  public async Task<IActionResult> Update(
                        string id,
                        [FromBody] UpdatePartyOrganizationRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new UpdatePartyOrganizationCommand(
                        id,
                        request.PartyId,
                        request.LegalName,
                        request.TaxId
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
                              /// Delete a partyOrganization (soft delete)
                              /// </summary>
                        [HttpDelete("{id}")]
                        [PermissionRequired("party-organizations.delete")]
                        public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
                              {
                              var command = new DeletePartyOrganizationCommand(id);
                              var result = await _mediator.Send(command, ct);

                              return result.IsSuccess
                              ? NoContent()
                              : NotFound(new { error = result.Error.Message });
                              }
                              }
