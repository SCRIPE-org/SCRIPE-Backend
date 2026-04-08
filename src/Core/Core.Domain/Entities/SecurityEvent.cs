using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// Immutable security event record for SIEM export and anomaly correlation.
/// Written by middleware, audit hooks, and anomaly detectors.
/// Read by SIEM exporters and the security dashboard.
///
/// Mapped to CEF (Common Event Format):
/// - CEF:0|NEXORA|Platform|1.0|{EventId}|{Description}|{Severity}|...
/// </summary>
public class SecurityEvent : AuditableEntity<Guid>
{
    /// <summary>
    /// Machine-readable event type identifier (e.g., "AUTH_FAILED", "GEO_BLOCKED").
    /// </summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary>
    /// Severity classification for SIEM alerting thresholds.
    /// </summary>
    public SecuritySeverity Severity { get; set; } = SecuritySeverity.Info;

    /// <summary>
    /// Event category for SIEM dashboard grouping.
    /// </summary>
    public SecurityEventCategory Category { get; set; } = SecurityEventCategory.Authentication;

    /// <summary>
    /// Human-readable description of the event.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Source IP address that triggered the event.
    /// </summary>
    public string? SourceIp { get; set; }

    /// <summary>
    /// GeoIP-resolved country code (ISO 3166-1 alpha-2).
    /// </summary>
    public string? CountryCode { get; set; }

    /// <summary>
    /// GeoIP-resolved city name.
    /// </summary>
    public string? City { get; set; }

    /// <summary>
    /// User agent string from the request.
    /// </summary>
    public string? UserAgent { get; set; }

    /// <summary>
    /// The admin or user ID involved (null for anonymous events).
    /// </summary>
    public Guid? ActorId { get; set; }

    /// <summary>
    /// Whether the actor is an admin (true) or user (false).
    /// </summary>
    public bool? IsAdmin { get; set; }

    /// <summary>
    /// Tenant context where the event occurred.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// HTTP method + path that triggered the event (e.g., "POST /api/v1/auth/login").
    /// </summary>
    public string? RequestPath { get; set; }

    /// <summary>
    /// JSON payload with additional context (varies by event type).
    /// </summary>
    public string? MetadataJson { get; set; }

    /// <summary>
    /// Device fingerprint hash for session correlation.
    /// </summary>
    public string? DeviceFingerprint { get; set; }

    /// <summary>
    /// Anomaly score (0.0-1.0) assigned by the anomaly detector.
    /// Null if not scored.
    /// </summary>
    public double? AnomalyScore { get; set; }

    /// <summary>
    /// Whether this event was sent to SIEM.
    /// </summary>
    public bool ExportedToSiem { get; set; } = false;

    /// <summary>
    /// SIEM export timestamp (null if not yet exported).
    /// </summary>
    public DateTime? SiemExportedAt { get; set; }
}
