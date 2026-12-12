using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Plugins.Application.Queries.GetPluginContext;

namespace API.Controllers.Plugins;

/// <summary>
/// Plugin Context API — provides tenant/user/feature context to Tier 2 plugins.
/// Tier 2 plugin servers call these endpoints using their plugin API key.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("plugin-api/v{version:apiVersion}/context")]
[Authorize]
[BelongsToModule("Plugins")]
[EnableRateLimiting("per-user")]
public class PluginContextController(ISender mediator) : ControllerBase
{
    /// <summary>Get current tenant information for the authenticated plugin</summary>
    [HttpGet("tenant")]
    [UserOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenantContext(CancellationToken ct)
    {
        var result = await mediator.Send(new GetPluginContextQuery(PluginContextKind.Tenant), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get current user information</summary>
    [HttpGet("user")]
    [UserOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUserContext(CancellationToken ct)
    {
        var result = await mediator.Send(new GetPluginContextQuery(PluginContextKind.User), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get enabled feature flags for the current tenant (stubbed — resolved by Entitlements)</summary>
    [HttpGet("features")]
    [UserOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFeatures(CancellationToken ct)
    {
        var result = await mediator.Send(
            new GetPluginContextQuery(PluginContextKind.Features),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
