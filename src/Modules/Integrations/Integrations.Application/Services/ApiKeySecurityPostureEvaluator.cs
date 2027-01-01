using Integrations.Application.DTOs;
using Integrations.Domain.Entities;

namespace Integrations.Application.Services;

/// <summary>
/// Pure, deterministic 7-check (+ 1 informational check) security posture evaluator
/// aligned 1:1 with the frontend <c>computeApiKeySecurityPosture</c> rubric and wire contract.
/// <para>
/// FLS side-channel invariant: any check backed by a field in <c>restrictedFields</c>
/// returns <c>Status = "restricted"</c>, <c>EarnedPoints = 0</c>, <c>Weight = 0</c>,
/// and <c>DetailValue = null</c> (excluded from <c>MaxScore</c>) so callers can never infer
/// whether hidden controls are configured.
/// </para>
/// </summary>
public static class ApiKeySecurityPostureEvaluator
{
    public static ApiKeySecurityPostureResponse Evaluate(
        ApiKey key,
        IReadOnlySet<string> restrictedFields,
        DateTime utcNow
    )
    {
        var checks = new List<ApiKeySecurityPostureCheck>(8);
        var recommendations = new List<ApiKeySecurityRecommendation>();

        // 1. active_lifecycle (15 pts) — restricted if any lifecycle field is FLS-masked.
        var lifecycleRestricted =
            IsRestricted(restrictedFields, "status")
            || IsRestricted(restrictedFields, "isActive")
            || IsRestricted(restrictedFields, "expiresAt")
            || IsRestricted(restrictedFields, "revokedAt");
        if (lifecycleRestricted)
        {
            checks.Add(new ApiKeySecurityPostureCheck("active_lifecycle", "restricted", 0, 0));
        }
        else
        {
            var isCurrentlyActive = !key.IsRevoked && !key.IsExpiredAt(utcNow);
            checks.Add(
                new ApiKeySecurityPostureCheck(
                    "active_lifecycle",
                    isCurrentlyActive ? "pass" : "fail",
                    isCurrentlyActive ? 15 : 0,
                    15
                )
            );
            if (!isCurrentlyActive)
            {
                recommendations.Add(
                    new ApiKeySecurityRecommendation("KEY_INACTIVE", "high", "lifecycle")
                );
            }
        }

        // 2. expiration_bounded (20 pts) — already-expired keys fail with 0 pts.
        if (IsRestricted(restrictedFields, "expiresAt"))
        {
            checks.Add(new ApiKeySecurityPostureCheck("expiration_bounded", "restricted", 0, 0));
        }
        else
        {
            double? days = key.ExpiresAt.HasValue
                ? (key.ExpiresAt.Value - utcNow).TotalDays
                : null;
            if (days is > 14.0)
            {
                checks.Add(
                    new ApiKeySecurityPostureCheck(
                        "expiration_bounded",
                        "pass",
                        20,
                        20,
                        DetailValue: (int)Math.Ceiling(days.Value)
                    )
                );
            }
            else if (days is > 0.0)
            {
                checks.Add(
                    new ApiKeySecurityPostureCheck(
                        "expiration_bounded",
                        "warn",
                        10,
                        20,
                        DetailValue: (int)Math.Ceiling(days.Value)
                    )
                );
                recommendations.Add(
                    new ApiKeySecurityRecommendation("EXPIRING_SOON", "medium", "expiration")
                );
            }
            else
            {
                checks.Add(
                    new ApiKeySecurityPostureCheck(
                        "expiration_bounded",
                        "fail",
                        0,
                        20,
                        DetailValue: days.HasValue ? 0 : null
                    )
                );
                recommendations.Add(
                    new ApiKeySecurityRecommendation("SET_EXPIRATION", "high", "expiration")
                );
            }
        }

        // 3. ip_allowlist (20 pts)
        if (IsRestricted(restrictedFields, "ipWhitelist"))
        {
            checks.Add(new ApiKeySecurityPostureCheck("ip_allowlist", "restricted", 0, 0));
        }
        else if (!string.IsNullOrWhiteSpace(key.IpWhitelist))
        {
            checks.Add(new ApiKeySecurityPostureCheck("ip_allowlist", "pass", 20, 20));
        }
        else
        {
            checks.Add(new ApiKeySecurityPostureCheck("ip_allowlist", "warn", 0, 20));
            recommendations.Add(
                new ApiKeySecurityRecommendation("ADD_IP_ALLOWLIST", "medium", "ip_allowlist")
            );
        }

        // 4. least_privilege_scopes (15 pts)
        if (IsRestricted(restrictedFields, "scopes"))
        {
            checks.Add(
                new ApiKeySecurityPostureCheck("least_privilege_scopes", "restricted", 0, 0)
            );
        }
        else
        {
            var scopes = key
                .Scopes.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                )
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var hasWildcard = scopes.Any(s => s.Contains('*', StringComparison.Ordinal));

            if (!hasWildcard && scopes.Count >= 1 && scopes.Count <= 5)
            {
                checks.Add(
                    new ApiKeySecurityPostureCheck(
                        "least_privilege_scopes",
                        "pass",
                        15,
                        15,
                        DetailValue: scopes.Count
                    )
                );
            }
            else if (!hasWildcard && scopes.Count >= 6 && scopes.Count <= 10)
            {
                checks.Add(
                    new ApiKeySecurityPostureCheck(
                        "least_privilege_scopes",
                        "warn",
                        10,
                        15,
                        DetailValue: scopes.Count
                    )
                );
                recommendations.Add(
                    new ApiKeySecurityRecommendation("TIGHTEN_SCOPES", "low", "scopes")
                );
            }
            else
            {
                checks.Add(
                    new ApiKeySecurityPostureCheck(
                        "least_privilege_scopes",
                        "fail",
                        0,
                        15,
                        DetailValue: scopes.Count
                    )
                );
                recommendations.Add(
                    new ApiKeySecurityRecommendation(
                        "TIGHTEN_SCOPES",
                        hasWildcard || scopes.Count > 10 ? "high" : "medium",
                        "scopes"
                    )
                );
            }
        }

        // 5. rate_limit_configured (10 pts)
        if (IsRestricted(restrictedFields, "rateLimitPerMinute"))
        {
            checks.Add(new ApiKeySecurityPostureCheck("rate_limit_configured", "restricted", 0, 0));
        }
        else if (key.RateLimitPerMinute is > 0)
        {
            checks.Add(
                new ApiKeySecurityPostureCheck(
                    "rate_limit_configured",
                    "pass",
                    10,
                    10,
                    DetailValue: key.RateLimitPerMinute.Value
                )
            );
        }
        else
        {
            checks.Add(new ApiKeySecurityPostureCheck("rate_limit_configured", "warn", 0, 10));
            recommendations.Add(
                new ApiKeySecurityRecommendation("SET_RATE_LIMIT", "low", "limits")
            );
        }

        // 6. monthly_quota_configured (10 pts)
        if (IsRestricted(restrictedFields, "monthlyQuota"))
        {
            checks.Add(
                new ApiKeySecurityPostureCheck("monthly_quota_configured", "restricted", 0, 0)
            );
        }
        else if (key.MonthlyQuota is > 0)
        {
            checks.Add(
                new ApiKeySecurityPostureCheck(
                    "monthly_quota_configured",
                    "pass",
                    10,
                    10,
                    DetailValue: key.MonthlyQuota.Value
                )
            );
        }
        else
        {
            checks.Add(new ApiKeySecurityPostureCheck("monthly_quota_configured", "warn", 0, 10));
            recommendations.Add(
                new ApiKeySecurityRecommendation("SET_MONTHLY_QUOTA", "low", "limits")
            );
        }

        // 7. rotation_freshness (10 pts)
        var anchorUtc = key.ModifiedAt ?? key.CreatedAt;
        var ageDays = Math.Max(0, (utcNow - anchorUtc).TotalDays);
        if (ageDays <= 90)
        {
            checks.Add(
                new ApiKeySecurityPostureCheck(
                    "rotation_freshness",
                    "pass",
                    10,
                    10,
                    DetailValue: (int)Math.Floor(ageDays)
                )
            );
        }
        else if (ageDays <= 180)
        {
            checks.Add(
                new ApiKeySecurityPostureCheck(
                    "rotation_freshness",
                    "warn",
                    5,
                    10,
                    DetailValue: (int)Math.Floor(ageDays)
                )
            );
            recommendations.Add(
                new ApiKeySecurityRecommendation("ROTATE_KEY", "medium", "lifecycle")
            );
        }
        else
        {
            checks.Add(
                new ApiKeySecurityPostureCheck(
                    "rotation_freshness",
                    "fail",
                    0,
                    10,
                    DetailValue: (int)Math.Floor(ageDays)
                )
            );
            recommendations.Add(
                new ApiKeySecurityRecommendation("ROTATE_KEY", "high", "lifecycle")
            );
        }

        // 8. Informational non-penalizing check: allowed_origins (weight 0).
        if (IsRestricted(restrictedFields, "allowedOrigins"))
        {
            checks.Add(new ApiKeySecurityPostureCheck("allowed_origins", "restricted", 0, 0));
        }
        else
        {
            var hasOrigins = !string.IsNullOrWhiteSpace(key.AllowedOrigins);
            checks.Add(
                new ApiKeySecurityPostureCheck(
                    "allowed_origins",
                    hasOrigins ? "pass" : "info",
                    0,
                    0,
                    DetailValue: hasOrigins ? "configured" : "not_configured"
                )
            );
            if (!hasOrigins && string.Equals(key.UseCase, "mobile_app", StringComparison.Ordinal))
            {
                recommendations.Add(
                    new ApiKeySecurityRecommendation(
                        "SET_ALLOWED_ORIGINS",
                        "low",
                        "allowed_origins"
                    )
                );
            }
        }

        var score = checks.Sum(c => c.EarnedPoints);
        var maxScore = checks.Sum(c => c.Weight);
        var pct = maxScore > 0 ? (double)score / maxScore * 100.0 : 0.0;
        var grade = pct switch
        {
            >= 80.0 => "strong",
            >= 60.0 => "good",
            >= 40.0 => "fair",
            _ => "weak",
        };

        return new ApiKeySecurityPostureResponse(score, maxScore, grade, checks, recommendations);
    }

    private static bool IsRestricted(IReadOnlySet<string> restrictedFields, string fieldName) =>
        restrictedFields.Contains(fieldName);
}
