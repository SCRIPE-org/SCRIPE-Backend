using Integrations.Application.DTOs;
using Integrations.Domain.Entities;

namespace Integrations.Application.Services;

/// <summary>
/// Pure, deterministic 7-check (+ 1 informational check) security posture evaluator
/// mirroring the Frontend live preview rubric identically.
/// <para>
/// FLS side-channel invariant: any check backed by a field in <c>restrictedFields</c>
/// returns <c>Status = "restricted"</c>, <c>EarnedPoints = 0</c>, and <c>Weight = 0</c>
/// (excluded from <c>MaxScore</c>) so callers can never infer whether hidden controls are set.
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

        // 1. active_lifecycle (15 pts)
        var isCurrentlyActive = !key.IsRevoked && !key.IsExpiredAt(utcNow);
        checks.Add(
            new ApiKeySecurityPostureCheck(
                "active_lifecycle",
                isCurrentlyActive ? "pass" : "fail",
                isCurrentlyActive ? 15 : 0,
                15
            )
        );

        // 2. expiration_bounded (20 pts)
        if (IsRestricted(restrictedFields, "expiresAt"))
        {
            checks.Add(new ApiKeySecurityPostureCheck("expiration_bounded", "restricted", 0, 0));
        }
        else if (!key.ExpiresAt.HasValue)
        {
            checks.Add(new ApiKeySecurityPostureCheck("expiration_bounded", "fail", 0, 20));
            recommendations.Add(
                new ApiKeySecurityRecommendation("set_expiration", "high", "edit_security")
            );
        }
        else if ((key.ExpiresAt.Value - utcNow).TotalDays > 14)
        {
            checks.Add(new ApiKeySecurityPostureCheck("expiration_bounded", "pass", 20, 20));
        }
        else
        {
            checks.Add(new ApiKeySecurityPostureCheck("expiration_bounded", "warn", 10, 20));
            recommendations.Add(
                new ApiKeySecurityRecommendation("renew_expiring_key", "medium", "edit_security")
            );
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
            checks.Add(new ApiKeySecurityPostureCheck("ip_allowlist", "fail", 0, 20));
            recommendations.Add(
                new ApiKeySecurityRecommendation("configure_ip_allowlist", "high", "edit_security")
            );
        }

        // 4. least_privilege_scopes (15 pts)
        if (IsRestricted(restrictedFields, "scopes"))
        {
            checks.Add(new ApiKeySecurityPostureCheck("least_privilege_scopes", "restricted", 0, 0));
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
            var hasWildcard = scopes.Any(s =>
                string.Equals(s, "*", StringComparison.Ordinal)
                || s.EndsWith(".*", StringComparison.Ordinal)
            );

            if (hasWildcard || scopes.Count > 10 || scopes.Count == 0)
            {
                checks.Add(new ApiKeySecurityPostureCheck("least_privilege_scopes", "fail", 0, 15));
                recommendations.Add(
                    new ApiKeySecurityRecommendation("narrow_scopes", "high", "edit_scopes")
                );
            }
            else if (scopes.Count <= 5)
            {
                checks.Add(new ApiKeySecurityPostureCheck("least_privilege_scopes", "pass", 15, 15));
            }
            else
            {
                checks.Add(new ApiKeySecurityPostureCheck("least_privilege_scopes", "warn", 10, 15));
                recommendations.Add(
                    new ApiKeySecurityRecommendation("review_scope_count", "low", "edit_scopes")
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
            checks.Add(new ApiKeySecurityPostureCheck("rate_limit_configured", "pass", 10, 10));
        }
        else
        {
            checks.Add(new ApiKeySecurityPostureCheck("rate_limit_configured", "fail", 0, 10));
            recommendations.Add(
                new ApiKeySecurityRecommendation("set_rate_limit", "medium", "edit_limits")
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
            checks.Add(new ApiKeySecurityPostureCheck("monthly_quota_configured", "pass", 10, 10));
        }
        else
        {
            checks.Add(new ApiKeySecurityPostureCheck("monthly_quota_configured", "fail", 0, 10));
            recommendations.Add(
                new ApiKeySecurityRecommendation("set_monthly_quota", "low", "edit_limits")
            );
        }

        // 7. rotation_freshness (10 pts)
        var anchorUtc = key.ModifiedAt ?? key.CreatedAt;
        var ageDays = Math.Max(0, (utcNow - anchorUtc).TotalDays);
        if (ageDays <= 90)
        {
            checks.Add(new ApiKeySecurityPostureCheck("rotation_freshness", "pass", 10, 10));
        }
        else if (ageDays <= 180)
        {
            checks.Add(new ApiKeySecurityPostureCheck("rotation_freshness", "warn", 5, 10));
            recommendations.Add(
                new ApiKeySecurityRecommendation("rotate_aging_key", "medium", "rotate")
            );
        }
        else
        {
            checks.Add(new ApiKeySecurityPostureCheck("rotation_freshness", "fail", 0, 10));
            recommendations.Add(
                new ApiKeySecurityRecommendation("rotate_stale_key", "high", "rotate")
            );
        }

        // 8. Informational allowed_origins (0 pts)
        if (IsRestricted(restrictedFields, "allowedOrigins"))
        {
            checks.Add(
                new ApiKeySecurityPostureCheck(
                    "allowed_origins",
                    "restricted",
                    0,
                    0,
                    IsInformational: true
                )
            );
        }
        else
        {
            checks.Add(
                new ApiKeySecurityPostureCheck(
                    "allowed_origins",
                    !string.IsNullOrWhiteSpace(key.AllowedOrigins)
                        ? "configured"
                        : "not_configured",
                    0,
                    0,
                    IsInformational: true
                )
            );
        }

        var scored = checks.Where(c => !c.IsInformational).ToList();
        var score = scored.Sum(c => c.EarnedPoints);
        var maxScore = scored.Sum(c => c.Weight);
        var pct = maxScore > 0 ? (double)score / maxScore * 100.0 : 0.0;
        var grade = pct switch
        {
            >= 85.0 => "strong",
            >= 70.0 => "good",
            >= 50.0 => "fair",
            _ => "weak",
        };

        return new ApiKeySecurityPostureResponse(score, maxScore, grade, checks, recommendations);
    }

    private static bool IsRestricted(IReadOnlySet<string> restrictedFields, string fieldName) =>
        restrictedFields.Contains(fieldName);
}
