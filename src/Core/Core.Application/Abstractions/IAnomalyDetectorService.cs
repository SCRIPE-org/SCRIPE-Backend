using Core.Domain.Enums;

namespace Core.Application.Abstractions;

/// <summary>
/// Anomaly detection service for real-time request analysis.
///
/// Scoring factors:
/// - Impossible travel (login from two distant locations within short time)
/// - New device + new location combination
/// - Abnormal request volume (spike detection)
/// - Off-hours access patterns
/// - Rapid privilege escalation attempts
/// - Known malicious IP databases
/// </summary>
public interface IAnomalyDetectorService
{
    /// <summary>
    /// Analyze a request and return an anomaly verdict with score.
    /// Score: 0.0 (normal) to 1.0 (definitely malicious).
    /// </summary>
    Task<AnomalyAnalysisResult> AnalyzeAsync(AnomalyContext context, CancellationToken ct = default);

    /// <summary>
    /// Record a successful authentication for baseline learning.
    /// The detector uses historical patterns to establish per-user baselines.
    /// </summary>
    Task RecordBaselineAsync(Guid actorId, bool isAdmin, string ipAddress, string userAgent, CancellationToken ct = default);
}

/// <summary>
/// Context for anomaly analysis.
/// </summary>
public sealed record AnomalyContext(
    Guid? ActorId,
    bool IsAdmin,
    string IpAddress,
    string? UserAgent,
    string? CountryCode,
    string? City,
    string RequestPath,
    string HttpMethod,
    Guid? TenantId,
    string? DeviceFingerprint
);

/// <summary>
/// Result of anomaly analysis.
/// </summary>
public sealed record AnomalyAnalysisResult(
    double Score,
    AnomalyVerdict Verdict,
    string[] Reasons,
    bool ShouldAlert
);
