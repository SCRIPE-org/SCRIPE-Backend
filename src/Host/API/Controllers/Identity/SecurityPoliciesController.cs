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

    // In-memory stores — in production replace with DbContext + repository
    private static readonly List<IpPolicyRecord> _ipPolicies = [];
    private static readonly List<DeviceSessionRecord> _deviceSessions = [];
    private static readonly List<SecurityEventRecord> _securityEvents = [];
    private static readonly object _lock = new();

    public SecurityPoliciesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    // ════════════════════════════════════════════
    //  IP POLICIES
    // ════════════════════════════════════════════

    /// <summary>
    /// Get all IP policies with pagination.
    /// </summary>
    [HttpGet("ip-policies")]
    [PermissionRequired("security.ip_policies.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetIpPolicies(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        pageSize = Math.Min(pageSize, 100);
        lock (_lock)
        {
            var query = _ipPolicies.OrderByDescending(p => p.CreatedAt).AsEnumerable();
            var total = query.Count();
            var items = query.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            return Ok(new { items, totalCount = total, page, pageSize });
        }
    }

    /// <summary>
    /// Create a new IP policy rule.
    /// </summary>
    [HttpPost("ip-policies")]
    [PermissionRequired("security.ip_policies.manage")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public IActionResult CreateIpPolicy([FromBody] CreateIpPolicyRequest request)
    {
        var policy = new IpPolicyRecord
        {
            Id = Guid.NewGuid().ToString(),
            Cidr = request.Cidr,
            PolicyType = request.PolicyType,
            Label = request.Label ?? string.Empty,
            Description = request.Description ?? string.Empty,
            CreatedAt = DateTime.UtcNow.ToString("o"),
            IsActive = true,
        };

        lock (_lock) { _ipPolicies.Add(policy); }
        return StatusCode(StatusCodes.Status201Created, policy);
    }

    /// <summary>
    /// Update an existing IP policy rule.
    /// </summary>
    [HttpPut("ip-policies/{id}")]
    [PermissionRequired("security.ip_policies.manage")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult UpdateIpPolicy(string id, [FromBody] UpdateIpPolicyRequest request)
    {
        lock (_lock)
        {
            var policy = _ipPolicies.FirstOrDefault(p => p.Id == id);
            if (policy == null) return NotFound();

            if (request.Cidr != null) policy.Cidr = request.Cidr;
            if (request.PolicyType != null) policy.PolicyType = request.PolicyType;
            if (request.Label != null) policy.Label = request.Label;
            if (request.Description != null) policy.Description = request.Description;

            return Ok(policy);
        }
    }

    /// <summary>
    /// Delete an IP policy rule.
    /// </summary>
    [HttpDelete("ip-policies/{id}")]
    [PermissionRequired("security.ip_policies.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult DeleteIpPolicy(string id)
    {
        lock (_lock)
        {
            _ipPolicies.RemoveAll(p => p.Id == id);
        }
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
    public IActionResult GetDeviceSessions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        pageSize = Math.Min(pageSize, 100);
        lock (_lock)
        {
            var query = _deviceSessions.OrderByDescending(s => s.LastActiveAt).AsEnumerable();
            var total = query.Count();
            var items = query.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            return Ok(new { items, totalCount = total, page, pageSize });
        }
    }

    /// <summary>
    /// Revoke a device session (remote logout).
    /// </summary>
    [HttpDelete("devices/{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult RevokeDevice(string id)
    {
        lock (_lock) { _deviceSessions.RemoveAll(s => s.Id == id); }
        return NoContent();
    }

    /// <summary>
    /// Revoke all device sessions (logout everywhere).
    /// </summary>
    [HttpDelete("devices")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult RevokeAllDevices()
    {
        lock (_lock) { _deviceSessions.Clear(); }
        return NoContent();
    }

    /// <summary>
    /// Trust a device (skip MFA on next login from this device).
    /// </summary>
    [HttpPost("devices/{id}/trust")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult TrustDevice(string id)
    {
        lock (_lock)
        {
            var session = _deviceSessions.FirstOrDefault(s => s.Id == id);
            if (session == null) return NotFound();
            session.IsTrusted = true;
            return Ok(session);
        }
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
        [FromQuery] DateTime? to = null)
    {
        pageSize = Math.Min(pageSize, 100);
        lock (_lock)
        {
            var query = _securityEvents.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(severity))
                query = query.Where(e => e.Severity.Equals(severity, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(category))
                query = query.Where(e => e.Category.Equals(category, StringComparison.OrdinalIgnoreCase));

            var ordered = query.OrderByDescending(e => e.Timestamp);
            var total = ordered.Count();
            var items = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            return Ok(new { items, totalCount = total, page, pageSize });
        }
    }

    /// <summary>
    /// Get security event statistics (counts by severity, category, time distribution).
    /// </summary>
    [HttpGet("events/stats")]
    [PermissionRequired("security.events.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetSecurityEventStats()
    {
        lock (_lock)
        {
            return Ok(new
            {
                totalEvents = _securityEvents.Count,
                bySeverity = _securityEvents.GroupBy(e => e.Severity)
                    .Select(g => new { severity = g.Key, count = g.Count() }),
                byCategory = _securityEvents.GroupBy(e => e.Category)
                    .Select(g => new { category = g.Key, count = g.Count() }),
                last24Hours = _securityEvents.Count(e => e.Timestamp > DateTime.UtcNow.AddHours(-24)),
                last7Days = _securityEvents.Count(e => e.Timestamp > DateTime.UtcNow.AddDays(-7)),
            });
        }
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
        [FromServices] IGeoIpService geoIpService)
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
    public IActionResult GetAnomalyConfig([FromServices] IAnomalyDetectorService anomalyDetector)
    {
        return Ok(new
        {
            enabled = true,
            riskThreshold = 0.7,
            evaluationWindowMinutes = 60,
            detectorType = "RuleBased",
            recentAlerts = Array.Empty<object>(),
        });
    }
}

// ── Request/Response Records ──

public record CreateIpPolicyRequest(string Cidr, string PolicyType, string? Label, string? Description);
public record UpdateIpPolicyRequest(string? Cidr, string? PolicyType, string? Label, string? Description);

public class IpPolicyRecord
{
    public string Id { get; set; } = string.Empty;
    public string Cidr { get; set; } = string.Empty;
    public string PolicyType { get; set; } = "Allow";
    public string Label { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public class DeviceSessionRecord
{
    public string Id { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public string Browser { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public DateTime LastActiveAt { get; set; }
    public bool IsTrusted { get; set; }
    public bool IsCurrent { get; set; }
}

public class SecurityEventRecord
{
    public string Id { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string Severity { get; set; } = "Info";
    public string Category { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
}
