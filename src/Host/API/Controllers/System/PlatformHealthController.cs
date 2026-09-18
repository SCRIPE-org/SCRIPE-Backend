using API.Extensions;
using Asp.Versioning;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Identity.Application.DTOs.PlatformHealth;
using Identity.Application.Queries.PlatformHealth;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Governed Platform Health and Observability endpoint for the Platform Command Center.
/// Strictly restricted to global Platform SuperAdmins with observability.view permission.
/// Returns sanitized runtime vitals, dependency latency pings, and registered module matrix.
/// Zero raw connection strings, hostnames, internal IPs, or stack traces are leaked.
/// Follows strict CQRS clean architecture: delegates all query handling to mediator.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/platform/health")]
[Authorize(Policy = "PlatformAdminPolicy")]
[PermissionRequired("observability.view")]
[BelongsToModule("System")]
public class PlatformHealthController : ControllerBase
{
    private readonly ISender _mediator;

    public PlatformHealthController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get real-time platform health, CLR runtime vitals, and infrastructure latencies.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(PlatformHealthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ResponseCache(Duration = 10, VaryByHeader = "Authorization")]
    public async Task<IActionResult> GetHealth(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetPlatformHealthQuery(), ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }
}
