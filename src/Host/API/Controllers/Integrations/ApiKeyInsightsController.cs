using API.Extensions;
using API.Filters;
using API.Services;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Services;
using Core.Infrastructure.Architecture;
using Integrations.Application.DTOs;
using Integrations.Application.Queries;
using Integrations.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Read-only dashboard summary, telemetry insights, redacted audit timeline,
/// and deterministic FLS-aware security posture endpoints for API keys.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/integrations/apikeys")]
[BelongsToModule("Integrations")]
[Resource("integrations")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class ApiKeyInsightsController(ISender mediator, ICurrentUser currentUser)
    : ControllerBase
{
    private IActionResult? TryGetTenantId(out Guid tenantId)
    {
        if (currentUser.TenantId is { } id)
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
    /// Gets tenant-scoped KPI counts, gap-filled daily usage trend, top 5 usage rankings,
    /// and per-key rolling-cycle quota usage for the API Keys dashboard.
    /// </summary>
    [HttpGet("dashboard-summary")]
    [PermissionRequired("apikeys.view")]
    [ProducesResponseType(typeof(ApiKeyDashboardSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetDashboardSummary(
        [FromQuery] int days = 30,
        [FromQuery] string? environment = null,
        CancellationToken ct = default
    )
    {
        if (TryGetTenantId(out var tenantId) is { } error)
            return error;

        ApiKeyEnvironment? parsedEnvironment = null;
        if (environment is not null)
        {
            if (!ApiKeyEnvironmentExtensions.TryParseStrict(environment, out var env))
            {
                return this.ErrorResult(
                    Error.Validation(
                        "ApiKey.InvalidEnvironment",
                        "Environment must be Production, Staging, or Development."
                    )
                );
            }
            parsedEnvironment = env;
        }

        var result = await mediator.Send(
            new GetApiKeyDashboardSummaryQuery(tenantId, days, parsedEnvironment),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Lists active same-tenant members eligible for assignment as an API key's operational owner.
    /// Requires <c>apikeys.create</c> or <c>apikeys.update</c>; intentionally omits email addresses.
    /// </summary>
    [HttpGet("owner-options")]
    [PermissionRequired("apikeys.view")]
    [ProducesResponseType(typeof(IReadOnlyList<ApiKeyOwnerOptionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetOwnerOptions(
        [FromQuery] string? search = null,
        [FromQuery] int take = 50,
        CancellationToken ct = default
    )
    {
        if (TryGetTenantId(out var tenantId) is { } error)
            return error;

        if (
            !currentUser.HasPermission("apikeys.create")
            && !currentUser.HasPermission("apikeys.update")
        )
        {
            return this.ErrorResult(
                Error.Forbidden(
                    "ApiKey.OwnerOptionsForbidden",
                    "Creating or updating API keys is required to list owner options."
                )
            );
        }

        var result = await mediator.Send(
            new GetApiKeyOwnerOptionsQuery(tenantId, search, take),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets detailed telemetry, recent activity, redacted audit timeline, principal metadata,
    /// and deterministic FLS-aware security posture for a single API key.
    /// </summary>
    [HttpGet("{id}/insights")]
    [PermissionRequired("apikeys.view")]
    [ProducesResponseType(typeof(ApiKeyInsightsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetApiKeyInsights(
        string id,
        [FromQuery] int days = 30,
        CancellationToken ct = default
    )
    {
        if (TryGetTenantId(out var tenantId) is { } error)
            return error;

        var result = await mediator.Send(new GetApiKeyInsightsQuery(id, tenantId, days), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Lists real ASP.NET Core v1 endpoints unlocked by the specified API key's granted scopes.
    /// Excludes human-only endpoints and suppresses scopes/endpoints when FLS restricts <c>scopes</c>.
    /// </summary>
    [HttpGet("{id}/endpoints")]
    [PermissionRequired("apikeys.view")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(ApiKeyUnlockedEndpointsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUnlockedEndpoints(
        string id,
        [FromServices] IApiKeyEndpointDiscoveryService endpointDiscovery,
        [FromServices] IRestrictedFieldsResolver? restrictedFieldsResolver = null,
        [FromServices] IConfiguration? configuration = null,
        CancellationToken ct = default
    )
    {
        if (TryGetTenantId(out var tenantId) is { } error)
            return error;

        var keyResult = await mediator.Send(new GetApiKeyByIdQuery(id, tenantId), ct);
        if (!keyResult.IsSuccess)
            return this.ErrorResult(keyResult.Error);

        var canonicalBaseUrl = ApiKeyPublicBaseUrlHelper.Resolve(configuration, Request);
        var restrictedFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (restrictedFieldsResolver is not null)
        {
            restrictedFields.UnionWith(
                await restrictedFieldsResolver.GetRestrictedFieldsAsync("apikeys", ct)
            );
            restrictedFields.UnionWith(
                await restrictedFieldsResolver.GetRestrictedFieldsAsync("integrations", ct)
            );
        }

        if (
            !currentUser.IsSystemProtectedUser
            && currentUser.RestrictedFields is { Count: > 0 }
        )
        {
            restrictedFields.UnionWith(RestrictedFieldsResolver.Resolve(currentUser, "apikeys"));
            restrictedFields.UnionWith(
                RestrictedFieldsResolver.Resolve(currentUser, "integrations")
            );
        }

        if (restrictedFields.Contains("scopes") || restrictedFields.Contains("*"))
        {
            return Ok(endpointDiscovery.BuildRestrictedResponse(canonicalBaseUrl));
        }

        var grantedScopes = keyResult
            .Value.Scopes.Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            )
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return Ok(endpointDiscovery.DiscoverUnlockedEndpoints(grantedScopes, canonicalBaseUrl));
    }
}
