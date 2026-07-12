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
      /// PartyRelationship management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("PartyKernel")]
[Authorize]
[EnableRateLimiting("per-user")]
public class PartyRelationshipsController : ControllerBase
{
private readonly ISender _mediator;

public PartyRelationshipsController(ISender mediator)
{
_mediator = mediator;
}

/// <summary>
      /// Get paginated list of partyRelationships
      /// </summary>
[HttpGet]
[PermissionRequired("party-relationships.view")]
public async Task<IActionResult> GetAll(
      [FromQuery] int page = 1,
      [FromQuery] int pageSize = 20,
      [FromQuery] string? search = null,
      CancellationToken ct = default)
      {
      // P5.3: Cap pageSize to prevent abuse
      pageSize = Math.Min(pageSize, 100);

      var query = new GetPartyRelationshipsQuery(page, pageSize, search);
      var result = await _mediator.Send(query, ct);

      return result.IsSuccess
      ? Ok(result.Value)
      : BadRequest(new { error = result.Error.Message });
      }

      /// <summary>
            /// Get partyRelationship by ID
            /// </summary>
      [HttpGet("{id}")]
      [PermissionRequired("party-relationships.view")]
      public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
            {
            var query = new GetPartyRelationshipByIdQuery(id);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Create a new partyRelationship
                  /// </summary>
            [HttpPost]
            [PermissionRequired("party-relationships.create")]
            public async Task<IActionResult> Create(
                  [FromBody] CreatePartyRelationshipRequest request,
                  CancellationToken ct = default)
                  {
                  var command = new CreatePartyRelationshipCommand(
                  request.SourcePartyId,
                  request.TargetPartyId,
                  request.RelationshipType,
                  request.ValidFrom,
                  request.ValidTo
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
                        /// Update an existing partyRelationship
                        /// </summary>
                  [HttpPut("{id}")]
                  [PermissionRequired("party-relationships.update")]
                  public async Task<IActionResult> Update(
                        string id,
                        [FromBody] UpdatePartyRelationshipRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new UpdatePartyRelationshipCommand(
                        id,
                        request.SourcePartyId,
                        request.TargetPartyId,
                        request.RelationshipType,
                        request.ValidFrom,
                        request.ValidTo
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
                              /// Delete a partyRelationship (soft delete)
                              /// </summary>
                        [HttpDelete("{id}")]
                        [PermissionRequired("party-relationships.delete")]
                        public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
                              {
                              var command = new DeletePartyRelationshipCommand(id);
                              var result = await _mediator.Send(command, ct);

                              return result.IsSuccess
                              ? NoContent()
                              : NotFound(new { error = result.Error.Message });
                              }
                              }
