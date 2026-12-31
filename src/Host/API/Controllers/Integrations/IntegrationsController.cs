using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using Integrations.Application.Commands;
using Integrations.Application.DTOs;
using Integrations.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Integration management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Integrations")]
[API.Filters.Resource("integrations")]
[Authorize]
[OperationalUserOnly]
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
    /// Resolves the current request's tenant for the ApiKey endpoints below, or produces the
    /// error response to return immediately when there is none. <c>ApiKey.TenantId</c> is
    /// non-nullable and this module has no global/system-row design for API keys, so a caller
    /// with no tenant context (e.g. a platform Super User who hasn't drilled into/impersonated
    /// a tenant) must be rejected cleanly instead of silently coalescing to <see cref="Guid.Empty"/>
    /// -- which for Create would persist a data-integrity-junk row against a nonexistent tenant,
    /// and for every other action would just silently return not-found/empty against a
    /// nonexistent tenant with no signal to the caller about why.
    /// </summary>
    /// <param name="tenantId">The resolved tenant when this returns null.</param>
    /// <returns>Null when a tenant context was resolved; otherwise the error <see cref="IActionResult"/> to return immediately.</returns>
    private IActionResult? TryGetTenantId(out Guid tenantId)
    {
        if (_currentUser.TenantId is { } id)
        {
            tenantId = id;
            return null;
        }

        tenantId = Guid.Empty;
        return this.ErrorResult(
            Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.")
        );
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
        CancellationToken ct = default
    )
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetIntegrationsQuery(page, pageSize, search);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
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

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new integration
    /// </summary>
    [HttpPost]
    [PermissionRequired("integrations.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateIntegration(
        [FromBody] CreateIntegrationRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateIntegrationCommand(request.Name, request.Description);

        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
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
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateIntegration(
        string id,
        [FromBody] UpdateIntegrationRequest request,
        CancellationToken ct = default
    )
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
            return this.ErrorResult(result.Error);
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
    public async Task<IActionResult> DeleteIntegration(string id, CancellationToken ct = default)
    {
        var command = new DeleteIntegrationCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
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
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        if (TryGetTenantId(out var tenantId) is { } error)
        {
            return error;
        }

        var query = new GetApiKeysQuery(tenantId, page, pageSize);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new API key for the current tenant
    /// </summary>
    [HttpPost("apikeys")]
    [PermissionRequired("apikeys.create")]
    [ProducesResponseType(typeof(CreateApiKeyResult), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> CreateApiKey(
        [FromBody] CreateApiKeyRequest request,
        CancellationToken ct = default
    )
    {
        if (TryGetTenantId(out var tenantId) is { } error)
        {
            return error;
        }

        var environment = Integrations.Domain.Entities.ApiKeyEnvironment.Production;
        if (request.Environment is not null)
        {
            if (
                !Integrations.Domain.Entities.ApiKeyEnvironmentExtensions.TryParseStrict(
                    request.Environment,
                    out environment
                )
            )
            {
                return this.ErrorResult(
                    Error.Validation(
                        "ApiKey.InvalidEnvironment",
                        "Environment must be Production, Staging, or Development."
                    )
                );
            }
        }

        var command = new CreateApiKeyCommand(
            tenantId,
            request.Name,
            request.Scopes,
            request.ExpiryDays,
            request.Description,
            request.RateLimitPerMinute,
            request.MonthlyQuota,
            request.IpWhitelist,
            environment,
            request.UseCase,
            request.IconKey,
            request.IconColor,
            request.AllowedOrigins,
            request.OwnerUserId,
            request.NotifyOnExpiry ?? true,
            request.NotifyOnUnusualActivity ?? false
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? Created("", result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Revoke an API key for the current tenant
    /// </summary>
    [HttpDelete("apikeys/{id}")]
    [PermissionRequired("apikeys.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RevokeApiKey(string id, CancellationToken ct = default)
    {
        if (TryGetTenantId(out var tenantId) is { } error)
        {
            return error;
        }

        var command = new RevokeApiKeyCommand(tenantId, id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Permanently delete an API key and all its logs (irreversible)
    /// </summary>
    [HttpDelete("apikeys/{id}/permanent")]
    [PermissionRequired("apikeys.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteApiKeyPermanently(
        string id,
        CancellationToken ct = default
    )
    {
        if (TryGetTenantId(out var tenantId) is { } error)
        {
            return error;
        }

        var command = new DeleteApiKeyCommand(id, tenantId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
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
        if (TryGetTenantId(out var tenantId) is { } error)
        {
            return error;
        }

        var query = new GetApiKeyByIdQuery(id, tenantId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update an API key (settings, scopes, rate limit, quota, IP whitelist)
    /// </summary>
    [HttpPut("apikeys/{id}")]
    [PermissionRequired("apikeys.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateApiKey(
        string id,
        [FromBody] UpdateApiKeyRequest request,
        CancellationToken ct = default
    )
    {
        if (TryGetTenantId(out var tenantId) is { } error)
        {
            return error;
        }

        var userId = _currentUser.Id?.ToString() ?? string.Empty;
        var userName = _currentUser.Username ?? string.Empty;

        var command = new UpdateApiKeyCommand(
            id,
            tenantId,
            request.Name,
            request.Description,
            request.Scopes,
            request.RateLimitPerMinute,
            request.BurstAllowancePercent,
            request.MonthlyQuota,
            request.QuotaResetDay,
            request.AlertThresholdPercent,
            request.IpWhitelist,
            userId,
            userName,
            request.UseCase,
            request.IconKey,
            request.IconColor,
            request.AllowedOrigins,
            request.OwnerUserId,
            request.NotifyOnExpiry,
            request.NotifyOnUnusualActivity,
            request.ExpiresAt,
            request.ClearExpiration
        );

        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Rotate an API key — generates new secret, preserves all settings
    /// </summary>
    [HttpPost("apikeys/{id}/rotate")]
    [PermissionRequired("apikeys.update")]
    [ProducesResponseType(typeof(CreateApiKeyResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RotateApiKey(string id, CancellationToken ct = default)
    {
        if (TryGetTenantId(out var tenantId) is { } error)
        {
            return error;
        }

        var command = new RotateApiKeyCommand(id, tenantId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get real-time stats for an API key (Redis + DB counters)
    /// </summary>
    [HttpGet("apikeys/{id}/stats")]
    [PermissionRequired("apikeys.view")]
    [ProducesResponseType(typeof(ApiKeyStatsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetApiKeyStats(string id, CancellationToken ct = default)
    {
        if (TryGetTenantId(out var tenantId) is { } error)
        {
            return error;
        }

        var query = new GetApiKeyStatsQuery(id, tenantId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get chart data (hourly or daily aggregated) for an API key
    /// </summary>
    [HttpGet("apikeys/{id}/chart-data")]
    [PermissionRequired("apikeys.view")]
    [ProducesResponseType(typeof(IReadOnlyList<ApiKeyChartDataPoint>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetApiKeyChartData(
        string id,
        [FromQuery] string granularity = "hourly",
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        [FromQuery] string? endpoint = null,
        [FromQuery] string? statusCodeGroup = null,
        CancellationToken ct = default
    )
    {
        var now = DateTime.UtcNow;
        var start = startDate ?? now.AddHours(-24);
        var end = endDate ?? now;
        var gran = granularity == "daily" ? ChartGranularity.Daily : ChartGranularity.Hourly;

        if (TryGetTenantId(out var tenantId) is { } error)
        {
            return error;
        }

        var query = new GetApiKeyChartDataQuery(
            id,
            tenantId,
            gran,
            start,
            end,
            endpoint,
            statusCodeGroup
        );
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get paginated activity log for an API key
    /// </summary>
    [HttpGet("apikeys/{id}/activity")]
    [PermissionRequired("apikeys.view")]
    [ProducesResponseType(typeof(PagedResult<ApiKeyActivityEntry>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetApiKeyActivity(
        string id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? endpoint = null,
        [FromQuery] string? method = null,
        [FromQuery] int? statusCode = null,
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] bool sortDesc = true,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        if (TryGetTenantId(out var tenantId) is { } error)
        {
            return error;
        }

        var query = new GetApiKeyActivityQuery(
            id,
            tenantId,
            page,
            pageSize,
            endpoint,
            method,
            statusCode,
            startDate,
            endDate,
            sortBy,
            sortDesc
        );
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}

/// <summary>
/// Represents the CreateApiKeyRequest type.
/// </summary>
public sealed record CreateApiKeyRequest(
    string Name,
    string Scopes,
    int? ExpiryDays,
    string? Description = null,
    int? RateLimitPerMinute = null,
    int? MonthlyQuota = null,
    string? IpWhitelist = null,
    string? Environment = null,
    string? UseCase = null,
    string? IconKey = null,
    string? IconColor = null,
    string? AllowedOrigins = null,
    string? OwnerUserId = null,
    bool? NotifyOnExpiry = null,
    bool? NotifyOnUnusualActivity = null
);

/// <summary>
/// Represents the UpdateApiKeyRequest type.
/// <para><c>Environment</c> is intentionally omitted and immutable after creation.</para>
/// </summary>
public sealed record UpdateApiKeyRequest(
    string? Name,
    string? Description,
    string? Scopes,
    int? RateLimitPerMinute,
    int? BurstAllowancePercent,
    int? MonthlyQuota,
    int? QuotaResetDay,
    int? AlertThresholdPercent,
    string? IpWhitelist,
    string? UseCase = null,
    string? IconKey = null,
    string? IconColor = null,
    string? AllowedOrigins = null,
    string? OwnerUserId = null,
    bool? NotifyOnExpiry = null,
    bool? NotifyOnUnusualActivity = null,
    DateTime? ExpiresAt = null,
    bool ClearExpiration = false
);
