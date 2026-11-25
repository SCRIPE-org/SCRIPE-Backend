using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Identity.Application.DTOs.PlatformHealth;
using Identity.Application.Queries.PlatformHealth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Governed Platform Health and Observability endpoint restricted to global Platform SuperAdmins.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/platform/health")]
[Authorize(Policy = "PlatformAdminPolicy")]
[PermissionRequired("observability.view")]
[BelongsToModule("System")]
[EnableRateLimiting("per-user")]
public sealed class PlatformHealthController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlatformHealthController"/> class.
    /// </summary>
    /// <param name="mediator">The AstraFlow mediator sender.</param>
    public PlatformHealthController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Gets real-time platform health, CLR runtime vitals, dependency latency pings, and module status.
    /// </summary>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>The sanitized platform health response.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(PlatformHealthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetHealth(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetPlatformHealthQuery(), ct);

        return Ok(result);
    }
}
