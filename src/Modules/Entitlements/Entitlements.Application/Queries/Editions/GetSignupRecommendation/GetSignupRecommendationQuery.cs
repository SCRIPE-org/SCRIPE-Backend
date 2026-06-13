using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Entitlements.Application.Queries.Editions.GetSignupRecommendation;

public sealed record SignupRecommendationResult(
    string RecommendedTier,
    string RecommendedEditionName,
    int Score,
    string Reason,
    string[] Reasons
);

public sealed record GetSignupRecommendationQuery(
    string? Vertical,
    string? TeamSize,
    string? Priorities,
    string Currency = "USD",
    string Lang = "en"
) : IQuery<Result<SignupRecommendationResult>>;

public sealed class GetSignupRecommendationQueryHandler(
    IPublicEditionProvider editionProvider
) : IRequestHandler<GetSignupRecommendationQuery, Result<SignupRecommendationResult>>
{
    public async Task<Result<SignupRecommendationResult>> Handle(
        GetSignupRecommendationQuery request, CancellationToken ct)
    {
        // Load live edition catalog — filter by vertical if provided to scope scoring
        var editions = await editionProvider.GetPublicEditionsAsync(
            categoryKey: request.Vertical,
            currency: request.Currency,
            lang: request.Lang,
            ct: ct);

        if (editions == null || editions.Count == 0)
        {
            // Fallback: suggest Pro (tier 1) when catalog is empty
            return Result<SignupRecommendationResult>.Success(new SignupRecommendationResult(
                RecommendedTier: "standard",
                RecommendedEditionName: "Pro",
                Score: 0,
                Reason: "catalog_empty",
                Reasons: ["recommendation.reason.catalog_empty"]));
        }

        // Exclude contact-sales editions — self-service discovery never recommends them
        var scorable = editions
            .Where(e => !string.Equals(e.CheckoutMode, "contact-sales", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (scorable.Count == 0)
            scorable = editions.ToList(); // all are enterprise — score them anyway

        // Parse priorities list (comma-delimited, e.g. "security,scale")
        var priorityList = string.IsNullOrWhiteSpace(request.Priorities)
            ? (HashSet<string>)[]
            : request.Priorities.Split(',', StringSplitOptions.RemoveEmptyEntries)
                        .Select(p => p.Trim().ToLowerInvariant())
                        .ToHashSet();

        // ── Score each edition ──────────────────────────────────────────────
        var scores = new List<(PublicEditionDto Edition, int Score)>();

        foreach (var edition in scorable)
        {
            int score = edition.Tier * 100;

            // Team size → tier gravity
            score += request.TeamSize switch
            {
                "2-10" => edition.Tier >= 1 ? 80 : 0,
                "11-50" => edition.Tier >= 1 ? 120 : 0,
                "51-200" => edition.Tier >= 2 ? 200 : (edition.Tier == 1 ? 100 : 0),
                "200+" => edition.Tier >= 2 ? 350 : 0,
                _ => 0,
            };

            // Priority keyword matching against feature names + badge
            if (priorityList.Count > 0)
            {
                var featureText = string.Join(" ",
                    edition.AllFeatures.Select(f => $"{f.Name} {f.DisplayLabelEn ?? ""}"))
                    .ToLowerInvariant();

                var badgeText = (edition.Badge ?? string.Empty).ToLowerInvariant();

                foreach (var priority in priorityList)
                {
                    if (featureText.Contains(priority, StringComparison.Ordinal) ||
                        badgeText.Contains(priority, StringComparison.Ordinal))
                        score += 100;
                }

                // Specific priority → tier boost
                if (priorityList.Contains("security") || priorityList.Contains("compliance"))
                    score += edition.Tier >= 2 ? 150 : 0;

                if (priorityList.Contains("scale") || priorityList.Contains("api"))
                    score += edition.Tier >= 1 ? 80 : 0;

                if (priorityList.Contains("support"))
                    score += edition.Tier >= 2 ? 120 : 0;
            }

            // Vertical match bonus
            if (!string.IsNullOrWhiteSpace(request.Vertical) &&
                string.Equals(edition.CategoryKey, request.Vertical, StringComparison.OrdinalIgnoreCase))
                score += 100;

            scores.Add((edition, score));
        }

        var best = scores.MaxBy(s => s.Score);

        // Map tier level to tier label
        var tierLabel = best.Edition.Tier switch
        {
            0 => "free",
            1 => "standard",
            2 => "enterprise",
            3 => "ultimate",
            _ => "standard",
        };

        // Build translatable reasons[] — locale keys rendered by the frontend
        var reasons = new List<string> { "recommendation.reason.scored" };

        if (!string.IsNullOrWhiteSpace(request.TeamSize))
        {
            reasons.Add(request.TeamSize switch
            {
                "solo" => "recommendation.reason.team.solo",
                "2-10" => "recommendation.reason.team.small",
                "11-50" => "recommendation.reason.team.medium",
                "51-200" => "recommendation.reason.team.large",
                "200+" => "recommendation.reason.team.enterprise",
                _ => "recommendation.reason.team.unknown",
            });
        }

        if (priorityList.Contains("security") || priorityList.Contains("compliance"))
            reasons.Add("recommendation.reason.priority.security");

        if (priorityList.Contains("scale") || priorityList.Contains("api"))
            reasons.Add("recommendation.reason.priority.scale");

        if (priorityList.Contains("support"))
            reasons.Add("recommendation.reason.priority.support");

        if (!string.IsNullOrWhiteSpace(request.Vertical) &&
            string.Equals(best.Edition.CategoryKey, request.Vertical, StringComparison.OrdinalIgnoreCase))
            reasons.Add("recommendation.reason.vertical_match");

        return Result<SignupRecommendationResult>.Success(new SignupRecommendationResult(
            RecommendedTier: tierLabel,
            RecommendedEditionName: best.Edition.Name,
            Score: best.Score,
            Reason: "scored",
            Reasons: [.. reasons]));
    }
}
