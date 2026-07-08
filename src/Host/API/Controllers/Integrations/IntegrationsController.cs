using Asp.Versioning;
using Core.Application.Common;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Integrations.Application.Commands;
using Integrations.Application.DTOs;
using Integrations.Application.Queries;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Core.Application.Abstractions;

namespace API.Controllers;

/// <summary>
      /// Integration management endpoints
      /// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Integrations")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class IntegrationsController : ControllerBase
{
private readonly ISender _mediator;
private readonly ICurrentUser _currentUser;

public IntegrationsController(ISender mediator, ICurrentUser currentUser)
{
_mediator = mediator;
_currentUser = currentUser;
}

/// <summary>
      /// Get paginated list of integrations
      /// </summary>
[HttpGet]
[PermissionRequired("integrations.view")]
[ProducesResponseType(typeof(PagedResult<IntegrationListResponse>), StatusCodes.Status200OK)]
      public async Task<IActionResult> GetIntegrations(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? search = null,
            CancellationToken ct = default)
            {
            // P5.3: Cap pageSize to prevent abuse
            pageSize = Math.Min(pageSize, 100);

            var query = new GetIntegrationsQuery(page, pageSize, search);
            var result = await _mediator.Send(query, ct);

            return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
            }

            /// <summary>
                  /// Get integration by ID
                  /// </summary>
            [HttpGet("{id}")]
            [PermissionRequired("integrations.view")]
            [ProducesResponseType(typeof(IntegrationResponse), StatusCodes.Status200OK)]
            [ProducesResponseType(StatusCodes.Status404NotFound)]
            public async Task<IActionResult> GetIntegration(string id, CancellationToken ct = default)
                  {
                  var query = new GetIntegrationByIdQuery(id);
                  var result = await _mediator.Send(query, ct);

                  return result.IsSuccess
                  ? Ok(result.Value)
                  : NotFound(new { error = result.Error.Message });
                  }

                  /// <summary>
                        /// Create a new integration
                        /// </summary>
                  [HttpPost]
                  [PermissionRequired("integrations.create")]
                  [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
                  [ProducesResponseType(StatusCodes.Status400BadRequest)]
                  [ProducesResponseType(StatusCodes.Status409Conflict)]
                  public async Task<IActionResult> CreateIntegration(
                        [FromBody] CreateIntegrationRequest request,
                        CancellationToken ct = default)
                        {
                        var command = new CreateIntegrationCommand(
                        request.Name,
                        request.Description
                        );

                        var result = await _mediator.Send(command, ct);

                        if (!result.IsSuccess)
                        {
                        return result.Error.Type switch
                        {
                        ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                        _ => BadRequest(new { error = result.Error.Message }),
                        };
                        }

                        return Created($"/api/v1/integrations/{result.Value}", new { id = result.Value });
                        }

                        /// <summary>
                              /// Update a integration
                              /// </summary>
                        [HttpPut("{id}")]
                        [PermissionRequired("integrations.update")]
                        [ProducesResponseType(StatusCodes.Status204NoContent)]
                        [ProducesResponseType(StatusCodes.Status404NotFound)]
                        public async Task<IActionResult> UpdateIntegration(
                              string id,
                              [FromBody] UpdateIntegrationRequest request,
                              CancellationToken ct = default)
                              {
                              var command = new UpdateIntegrationCommand(
                              id,
                              request.Name,
                              request.Description,
                              request.IsActive ?? true
                              );

                              var result = await _mediator.Send(command, ct);

                              if (!result.IsSuccess)
                              {
                              return result.Error.Type switch
                              {
                              ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                              ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                              _ => BadRequest(new { error = result.Error.Message }),
                              };
                              }

                              return NoContent();
                              }

                              /// <summary>
                                    /// Delete a integration (soft delete)
                                    /// </summary>
                              [HttpDelete("{id}")]
                              [PermissionRequired("integrations.delete")]
                              [ProducesResponseType(StatusCodes.Status204NoContent)]
                              [ProducesResponseType(StatusCodes.Status404NotFound)]
                              public async Task<IActionResult> DeleteIntegration(string id, CancellationToken ct =
                                    default)
                                    {
                                    var command = new DeleteIntegrationCommand(id);
                                    var result = await _mediator.Send(command, ct);

                                    return result.IsSuccess
                                    ? NoContent()
                                    : NotFound(new { error = result.Error.Message });
                                    }

    /// <summary>
    /// Get paginated list of API keys for the current tenant
    /// </summary>
    [HttpGet("apikeys")]
    [PermissionRequired("apikeys.view")]
    [ProducesResponseType(typeof(PagedResult<ApiKeyResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetApiKeys(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var query = new GetApiKeysQuery(tenantId, page, pageSize);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Create a new API key for the current tenant
    /// </summary>
    [HttpPost("apikeys")]
    [PermissionRequired("apikeys.create")]
    [ProducesResponseType(typeof(CreateApiKeyResult), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateApiKey(
        [FromBody] CreateApiKeyRequest request,
        CancellationToken ct = default)
    {
        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var command = new CreateApiKeyCommand(tenantId, request.Name, request.Scopes, request.ExpiryDays);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? Created("", result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Revoke an API key for the current tenant
    /// </summary>
    [HttpDelete("apikeys/{id}")]
    [PermissionRequired("apikeys.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RevokeApiKey(string id, CancellationToken ct = default)
    {
        if (!Guid.TryParse(id, out var keyId))
        {
            return BadRequest(new { error = "Invalid ID format." });
        }

        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var command = new RevokeApiKeyCommand(tenantId, keyId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? NoContent()
            : NotFound(new { error = result.Error.Message });
    }
}

public sealed record CreateApiKeyRequest(string Name, string Scopes, int? ExpiryDays);
