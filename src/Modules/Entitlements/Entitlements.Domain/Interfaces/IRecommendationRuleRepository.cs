using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository contract for managing RecommendationRule domain entities.
/// </summary>
public interface IRecommendationRuleRepository : IRepository<RecommendationRule, Guid>
{
    /// <summary>Get all active rules for the scoring engine, ordered by Priority descending, with RecommendedEdition navigation included. Pass null categoryId to return rules across all categories.</summary>
    Task<IReadOnlyList<RecommendationRule>> GetRulesForScoringAsync(
        Guid? categoryId,
        CancellationToken ct = default
    );

    /// <summary>Get a paginated list of recommendation rules for admin management with optional search, category filter, and inactive inclusion.</summary>
    Task<(IReadOnlyList<RecommendationRule> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        Guid? categoryId = null,
        bool includeInactive = false,
        CancellationToken ct = default
    );

    /// <summary>Get a paginated list of recommendation rules for admin management ordered by ascending priority, including inactive rules.</summary>
    Task<(IReadOnlyList<RecommendationRule> Items, int TotalCount)> GetAdminPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        Guid? categoryId = null,
        bool? isSystem = null,
        CancellationToken ct = default
    );

    /// <summary>Check if a rule with the given name already exists. Supply excludeId to allow the owning rule through on edit.</summary>
    Task<bool> NameExistsAsync(string name, Guid? excludeId = null, CancellationToken ct = default);
}
