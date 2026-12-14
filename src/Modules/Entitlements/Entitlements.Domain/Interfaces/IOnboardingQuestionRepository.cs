using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository contract for managing OnboardingQuestion domain entities.
/// </summary>
public interface IOnboardingQuestionRepository : IRepository<OnboardingQuestion, Guid>
{
    /// <summary>Get all active questions for the signup flow for a given category, ordered by SortOrder, with Options eagerly loaded. Pass null for global questions shown to all industries.</summary>
    Task<IReadOnlyList<OnboardingQuestion>> GetFlowAsync(
        Guid? categoryId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get the COMPLETE active onboarding graph in one query: every active question across
    /// ALL verticals (globals + every category), with Options and their visibility Conditions
    /// eagerly loaded, ordered by SortOrder. Used by the signup wizard so it can evaluate all
    /// branching (DependsOnQuestionKey/Value + option conditions) client-side with zero refetch.
    /// Reuses the same eager includes as <see cref="GetFlowAsync"/> (no N+1).
    /// </summary>
    Task<IReadOnlyList<OnboardingQuestion>> GetFullFlowAsync(CancellationToken ct = default);

    /// <summary>Find a question with its Options collection loaded with no tracking.</summary>
    Task<OnboardingQuestion?> GetWithOptionsAsync(Guid id, CancellationToken ct = default);

    /// <summary>Find a question with its Options collection loaded and tracked for update.</summary>
    Task<OnboardingQuestion?> GetWithOptionsTrackedAsync(Guid id, CancellationToken ct = default);

    /// <summary>Find a question by its stable Key slug. Returns null if not found.</summary>
    Task<OnboardingQuestion?> GetByKeyAsync(string key, CancellationToken ct = default);

    /// <summary>Check if a question Key slug is already taken. Supply excludeId to allow the owning question through on edit.</summary>
    Task<bool> KeyExistsAsync(string key, Guid? excludeId = null, CancellationToken ct = default);

    /// <summary>Get a paginated list of questions for admin management with optional search, category filter, and inactive inclusion.</summary>
    Task<(IReadOnlyList<OnboardingQuestion> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        Guid? categoryId = null,
        bool includeInactive = false,
        CancellationToken ct = default
    );
}
