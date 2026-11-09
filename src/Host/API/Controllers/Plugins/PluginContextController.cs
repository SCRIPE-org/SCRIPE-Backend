using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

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
public class PluginContextController(ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Get current tenant information for the authenticated plugin</summary>
    [HttpGet("tenant")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetTenantContext()
    {
        return Ok(new { tenantId = currentUser.TenantId });
    }

    /// <summary>Get current user information</summary>
    [HttpGet("user")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetUserContext()
    {
        return Ok(
            new
            {
                userId = currentUser.Id,
                username = currentUser.Username,
                tenantId = currentUser.TenantId,
            }
        );
    }

    /// <summary>Get enabled feature flags for the current tenant (stubbed — resolved by Entitlements)</summary>
    [HttpGet("features")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetFeatures()
    {
        return Ok(new { features = Array.Empty<string>() });
    }
}
