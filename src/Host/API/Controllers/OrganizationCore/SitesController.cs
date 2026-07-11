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
      /// Site management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("OrganizationCore")]
[Authorize]
[EnableRateLimiting("per-user")]
public class SitesController : ControllerBase
{
private readonly ISender _mediator;

public SitesController(ISender mediator)
{
_mediator = mediator;
}

/// <summary>
      /// Get paginated list of sites
      /// </summary>
[HttpGet]
[PermissionRequired("sites.view")]
public async Task<IActionResult> GetAll(
      [FromQuery] int page = 1,
      [FromQuery] int pageSize = 20,
      [FromQuery] string? search = null,
      CancellationToken ct = default)
      {
      // P5.3: Cap pageSize to prevent abuse
      pageSize = Math.Min(pageSize, 100);

      var query = new GetSitesQuery(page, pageSize, search);
      var result = await _mediator.Send(query, ct);

      return result.IsSuccess
      ? Ok(result.Value)
      : BadRequest(new { error = result.Error.Message });
      }

      /// <summary>
            /// Get site by ID
            /// </summary>
      [HttpGet("{id}")]
      [PermissionRequired("sites.view")]
      public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
            {
            var query = new GetSiteByIdQuery(id);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Create a new site
                  /// </summary>
            [HttpPost]
            [PermissionRequired("sites.create")]
            public async Task<IActionResult> Create(
                  [FromBody] CreateSiteRequest request,
                  CancellationToken ct = default)
                  {
                  var command = new CreateSiteCommand(
                  request.Name,
                  request.BranchId,
                  request.Address,
                  request.TimeZone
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
                        /// Update an existing site
                        /// </summary>
                  [HttpPut("{id}")]
                  [PermissionRequired("sites.update")]
                  public async Task<IActionResult> Update(
                        string id,
                        [FromBody] UpdateSiteRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new UpdateSiteCommand(
                        id,
                        request.Name,
                        request.BranchId,
                        request.Address,
                        request.TimeZone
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
                              /// Delete a site (soft delete)
                              /// </summary>
                        [HttpDelete("{id}")]
                        [PermissionRequired("sites.delete")]
                        public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
                              {
                              var command = new DeleteSiteCommand(id);
                              var result = await _mediator.Send(command, ct);

                              return result.IsSuccess
                              ? NoContent()
                              : NotFound(new { error = result.Error.Message });
                              }
                              }
