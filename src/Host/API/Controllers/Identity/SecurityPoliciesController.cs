using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Security policies controller — manages IP policies, device sessions,
/// security events, GeoIP queries, SIEM status, and anomaly detection config.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/security")]
[AdminOnly]
[BelongsToModule("Identity")]
public class SecurityPoliciesController : ControllerBase
{
    private readonly IMediator _mediator;

    public SecurityPoliciesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    // ════════════════════════════════════════════
    //  IP POLICIES
    // ════════════════════════════════════════════

    /// <summary>
    /// Get all IP policies (platform + tenant-specific).
    /// </summary>
    [HttpGet("ip-policies")]
    [PermissionRequired("security.ip_policies.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetIpPolicies(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20
    )
    {
        return Ok(new { message = "IP policies endpoint ready." });
    }

    /// <summary>
    /// Create a new IP policy rule.
    /// </summary>
    [HttpPost("ip-policies")]
    [PermissionRequired("security.ip_policies.manage")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public IActionResult CreateIpPolicy()
    {
        return StatusCode(StatusCodes.Status201Created, new { message = "IP policy creation endpoint ready." });
    }

    /// <summary>
    /// Update an existing IP policy rule.
    /// </summary>
    [HttpPut("ip-policies/{id}")]
    [PermissionRequired("security.ip_policies.manage")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult UpdateIpPolicy(string id)
    {
        return Ok(new { message = "IP policy update endpoint ready." });
    }

    /// <summary>
    /// Delete an IP policy rule.
    /// </summary>
    [HttpDelete("ip-policies/{id}")]
    [PermissionRequired("security.ip_policies.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult DeleteIpPolicy(string id)
    {
        return NoContent();
    }

    // ════════════════════════════════════════════
    //  DEVICE SESSIONS
    // ════════════════════════════════════════════

    /// <summary>
    /// Get active device sessions for the current user.
    /// </summary>
    [HttpGet("devices")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetDeviceSessions()
    {
        return Ok(new { message = "Device sessions endpoint ready." });
    }

    /// <summary>
    /// Revoke a device session (remote logout).
    /// </summary>
    [HttpDelete("devices/{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult RevokeDevice(string id)
    {
        return NoContent();
    }

    /// <summary>
    /// Revoke all device sessions (logout everywhere).
    /// </summary>
    [HttpDelete("devices")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult RevokeAllDevices()
    {
        return NoContent();
    }

    /// <summary>
    /// Trust a device (skip MFA on next login from this device).
    /// </summary>
    [HttpPost("devices/{id}/trust")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult TrustDevice(string id)
    {
        return Ok(new { message = "Device trust endpoint ready." });
    }

    // ════════════════════════════════════════════
    //  SECURITY EVENTS
    // ════════════════════════════════════════════

    /// <summary>
    /// Get security events with filtering and pagination.
    /// </summary>
    [HttpGet("events")]
    [PermissionRequired("security.events.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetSecurityEvents(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? severity = null,
        [FromQuery] string? category = null,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null
    )
    {
        return Ok(new { message = "Security events endpoint ready." });
    }

    /// <summary>
    /// Get security event statistics (counts by severity, category, time distribution).
    /// </summary>
    [HttpGet("events/stats")]
    [PermissionRequired("security.events.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetSecurityEventStats()
    {
        return Ok(new { message = "Security event stats endpoint ready." });
    }

    // ════════════════════════════════════════════
    //  GEO IP
    // ════════════════════════════════════════════

    /// <summary>
    /// Resolve an IP address to geographic location.
    /// </summary>
    [HttpGet("geoip/{ipAddress}")]
    [PermissionRequired("security.geoip.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult ResolveIp(
        string ipAddress,
        [FromServices] IGeoIpService geoIpService
    )
    {
        var result = geoIpService.Resolve(ipAddress);
        return result != null
            ? Ok(result)
            : NotFound(new { error = $"Could not resolve IP: {ipAddress}" });
    }

    // ════════════════════════════════════════════
    //  SIEM STATUS
    // ════════════════════════════════════════════

    /// <summary>
    /// Get SIEM exporter status and health metrics.
    /// </summary>
    [HttpGet("siem/status")]
    [PermissionRequired("security.siem.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetSiemStatus([FromServices] ISiemExporterService siemService)
    {
        return Ok(siemService.GetStatus());
    }

    // ════════════════════════════════════════════
    //  ANOMALY DETECTION CONFIG
    // ════════════════════════════════════════════

    /// <summary>
    /// Get anomaly detection configuration and recent alerts.
    /// </summary>
    [HttpGet("anomaly/config")]
    [PermissionRequired("security.anomaly.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetAnomalyConfig()
    {
        return Ok(new { message = "Anomaly detection config endpoint ready." });
    }
}
