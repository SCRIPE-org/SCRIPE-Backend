namespace Core.Domain.Enums;

// ═══════════════════════════════════════════════════════════
//  SECURITY EVENT ENUMS
//  Used by SecurityEvent, AnomalyDetector, SIEM integration
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Security event severity levels (aligned with SIEM standards: CEF/LEEF).
/// </summary>
public enum SecuritySeverity
{
    Info = 0,
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4,
}

/// <summary>
/// Categorization of security events for SIEM indexing and alerting.
/// </summary>
public enum SecurityEventCategory
{
    Authentication = 0,
    Authorization = 1,
    DataAccess = 2,
    Configuration = 3,
    AnomalyDetected = 4,
    PolicyViolation = 5,
    BruteForce = 6,
    GeoBlock = 7,
    IpBlock = 8,
    SessionHijack = 9,
    PrivilegeEscalation = 10,
    DataExfiltration = 11,
}

/// <summary>
/// IP policy action types for firewall rules.
/// </summary>
public enum IpPolicyAction
{
    Allow = 0,
    Block = 1,
    RateLimit = 2,
    Monitor = 3,
}

/// <summary>
/// Device session status for device trust management.
/// </summary>
public enum DeviceSessionStatus
{
    Active = 0,
    Expired = 1,
    Revoked = 2,
    Suspicious = 3,
}

/// <summary>
/// Anomaly detection outcome for request analysis.
/// </summary>
public enum AnomalyVerdict
{
    Normal = 0,
    Suspicious = 1,
    Blocked = 2,
    RequiresMfa = 3,
}
