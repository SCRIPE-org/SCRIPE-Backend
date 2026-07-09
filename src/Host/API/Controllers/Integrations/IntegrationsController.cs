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

    /// <summary>
    /// Permanently delete an API key and all its logs (irreversible)
    /// </summary>
    [HttpDelete("apikeys/{id}/permanent")]
    [PermissionRequired("apikeys.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteApiKeyPermanently(string id, CancellationToken ct = default)
    {
        if (!Guid.TryParse(id, out var keyId))
        {
            return BadRequest(new { error = "Invalid ID format." });
        }

        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var command = new DeleteApiKeyCommand(keyId, tenantId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? NoContent()
            : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get full detail of a single API key
    /// </summary>
    [HttpGet("apikeys/{id}")]
    [PermissionRequired("apikeys.view")]
    [ProducesResponseType(typeof(ApiKeyDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetApiKey(string id, CancellationToken ct = default)
    {
        if (!Guid.TryParse(id, out var keyId))
            return BadRequest(new { error = "Invalid ID format." });

        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var query = new GetApiKeyByIdQuery(keyId, tenantId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Update an API key (settings, scopes, rate limit, quota, IP whitelist)
    /// </summary>
    [HttpPut("apikeys/{id}")]
    [PermissionRequired("apikeys.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateApiKey(
        string id,
        [FromBody] UpdateApiKeyRequest request,
        CancellationToken ct = default)
    {
        if (!Guid.TryParse(id, out var keyId))
            return BadRequest(new { error = "Invalid ID format." });

        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var userId = _currentUser.Id?.ToString() ?? string.Empty;
        var userName = _currentUser.Username ?? string.Empty;

        var command = new UpdateApiKeyCommand(
            keyId, tenantId,
            request.Name, request.Description, request.Scopes,
            request.RateLimitPerMinute, request.BurstAllowancePercent,
            request.MonthlyQuota, request.QuotaResetDay, request.AlertThresholdPercent,
            request.IpWhitelist,
            userId, userName);

        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? NoContent()
            : result.Error.Type == ErrorType.NotFound
                ? NotFound(new { error = result.Error.Message })
                : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Rotate an API key — generates new secret, preserves all settings
    /// </summary>
    [HttpPost("apikeys/{id}/rotate")]
    [PermissionRequired("apikeys.update")]
    [ProducesResponseType(typeof(CreateApiKeyResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RotateApiKey(string id, CancellationToken ct = default)
    {
        if (!Guid.TryParse(id, out var keyId))
            return BadRequest(new { error = "Invalid ID format." });

        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var command = new RotateApiKeyCommand(keyId, tenantId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get real-time stats for an API key (Redis + DB counters)
    /// </summary>
    [HttpGet("apikeys/{id}/stats")]
    [PermissionRequired("apikeys.view")]
    [ProducesResponseType(typeof(ApiKeyStatsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetApiKeyStats(string id, CancellationToken ct = default)
    {
        if (!Guid.TryParse(id, out var keyId))
            return BadRequest(new { error = "Invalid ID format." });

        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var query = new GetApiKeyStatsQuery(keyId, tenantId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get chart data (hourly or daily aggregated) for an API key
    /// </summary>
    [HttpGet("apikeys/{id}/chart-data")]
    [PermissionRequired("apikeys.view")]
    [ProducesResponseType(typeof(IReadOnlyList<ApiKeyChartDataPoint>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetApiKeyChartData(
        string id,
        [FromQuery] string granularity = "hourly",
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        [FromQuery] string? endpoint = null,
        [FromQuery] string? statusCodeGroup = null,
        CancellationToken ct = default)
    {
        if (!Guid.TryParse(id, out var keyId))
            return BadRequest(new { error = "Invalid ID format." });

        var now = DateTime.UtcNow;
        var start = startDate ?? now.AddHours(-24);
        var end = endDate ?? now;
        var gran = granularity == "daily" ? ChartGranularity.Daily : ChartGranularity.Hourly;

        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var query = new GetApiKeyChartDataQuery(keyId, tenantId, gran, start, end, endpoint, statusCodeGroup);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get paginated activity log for an API key
    /// </summary>
    [HttpGet("apikeys/{id}/activity")]
    [PermissionRequired("apikeys.view")]
    [ProducesResponseType(typeof(PagedResult<ApiKeyActivityEntry>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetApiKeyActivity(
        string id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? endpoint = null,
        [FromQuery] string? method = null,
        [FromQuery] int? statusCode = null,
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        CancellationToken ct = default)
    {
        if (!Guid.TryParse(id, out var keyId))
            return BadRequest(new { error = "Invalid ID format." });

        pageSize = Math.Min(pageSize, 100);
        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var query = new GetApiKeyActivityQuery(keyId, tenantId, page, pageSize,
            endpoint, method, statusCode, startDate, endDate);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
    }
}

public sealed record CreateApiKeyRequest(string Name, string Scopes, int? ExpiryDays);

public sealed record UpdateApiKeyRequest(
    string? Name,
    string? Description,
    string? Scopes,
    int? RateLimitPerMinute,
    int? BurstAllowancePercent,
    int? MonthlyQuota,
    int? QuotaResetDay,
    int? AlertThresholdPercent,
    string? IpWhitelist
);
