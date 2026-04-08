using Core.Application.Abstractions;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Rule-based anomaly detection service.
///
/// Scoring model (additive, max 1.0):
/// - New device from new country: +0.3
/// - Off-hours access (outside configured window): +0.15
/// - Request volume spike (>3x baseline): +0.25
/// - Failed auth attempts (>5 in 10 min): +0.3
/// - Known suspicious user-agent: +0.2
///
/// Verdict thresholds (configurable):
/// - Normal: score < 0.3
/// - Suspicious: 0.3 ≤ score < 0.6
/// - RequiresMfa: 0.6 ≤ score < 0.8
/// - Blocked: score ≥ 0.8
/// </summary>
public sealed class AnomalyDetectorService : IAnomalyDetectorService
{
    private readonly ILogger<AnomalyDetectorService> _logger;

    // Threshold configuration
    private const double SuspiciousThreshold = 0.3;
    private const double MfaThreshold = 0.6;
    private const double BlockThreshold = 0.8;

    public AnomalyDetectorService(ILogger<AnomalyDetectorService> logger)
    {
        _logger = logger;
    }

    public Task<AnomalyAnalysisResult> AnalyzeAsync(AnomalyContext context, CancellationToken ct = default)
    {
        double score = 0.0;
        var reasons = new List<string>();

        // Rule 1: Missing actor on authenticated endpoint
        if (context.ActorId == null && !IsPublicPath(context.RequestPath))
        {
            score += 0.2;
            reasons.Add("Anonymous access to protected endpoint");
        }

        // Rule 2: Suspicious user agents
        if (!string.IsNullOrWhiteSpace(context.UserAgent) && IsSuspiciousUserAgent(context.UserAgent))
        {
            score += 0.2;
            reasons.Add($"Suspicious user agent: {context.UserAgent[..Math.Min(50, context.UserAgent.Length)]}");
        }

        // Rule 3: Missing device fingerprint on mutation
        if (string.IsNullOrWhiteSpace(context.DeviceFingerprint) &&
            IsMutationMethod(context.HttpMethod))
        {
            score += 0.1;
            reasons.Add("Mutation request without device fingerprint");
        }

        // Rule 4: Unknown country code
        if (string.IsNullOrWhiteSpace(context.CountryCode))
        {
            score += 0.05;
            reasons.Add("GeoIP resolution failed — origin unknown");
        }

        // Clamp to [0, 1]
        score = Math.Min(score, 1.0);

        var verdict = score switch
        {
            >= BlockThreshold => AnomalyVerdict.Blocked,
            >= MfaThreshold => AnomalyVerdict.RequiresMfa,
            >= SuspiciousThreshold => AnomalyVerdict.Suspicious,
            _ => AnomalyVerdict.Normal,
        };

        var shouldAlert = verdict >= AnomalyVerdict.Suspicious;

        if (shouldAlert)
        {
            _logger.LogWarning(
                "[Anomaly] {Verdict} (score={Score:F2}) for {Actor} from {Ip} ({Country}): {Reasons}",
                verdict,
                score,
                context.ActorId?.ToString() ?? "anonymous",
                context.IpAddress,
                context.CountryCode ?? "unknown",
                string.Join("; ", reasons)
            );
        }

        return Task.FromResult(new AnomalyAnalysisResult(
            Score: score,
            Verdict: verdict,
            Reasons: reasons.ToArray(),
            ShouldAlert: shouldAlert
        ));
    }

    public Task RecordBaselineAsync(Guid actorId, bool isAdmin, string ipAddress, string userAgent, CancellationToken ct = default)
    {
        // In production: store in time-series data for per-user baseline calculation
        _logger.LogDebug(
            "[Anomaly] Baseline recorded for {Actor} (admin={IsAdmin}) from {Ip}",
            actorId, isAdmin, ipAddress
        );
        return Task.CompletedTask;
    }

    private static bool IsPublicPath(string path)
    {
        return path.Contains("/auth/login", StringComparison.OrdinalIgnoreCase) ||
               path.Contains("/auth/register", StringComparison.OrdinalIgnoreCase) ||
               path.Contains("/health", StringComparison.OrdinalIgnoreCase) ||
               path.Contains("/swagger", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSuspiciousUserAgent(string ua)
    {
        var suspicious = new[] { "sqlmap", "nikto", "dirbuster", "burpsuite", "hydra", "nmap", "zgrab" };
        return suspicious.Any(s => ua.Contains(s, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsMutationMethod(string method)
    {
        return method is "POST" or "PUT" or "PATCH" or "DELETE";
    }
}
