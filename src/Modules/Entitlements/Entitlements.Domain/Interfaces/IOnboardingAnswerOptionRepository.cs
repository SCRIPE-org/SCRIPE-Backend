using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository contract for managing OnboardingAnswerOption entities.
/// </summary>
public interface IOnboardingAnswerOptionRepository : IRepository<OnboardingAnswerOption, Guid>
{
    /// <summary>Get all active options for a question, ordered by SortOrder, with Conditions loaded.</summary>
    Task<IReadOnlyList<OnboardingAnswerOption>> GetByQuestionAsync(
        Guid questionId,
        CancellationToken ct = default
    );

    /// <summary>Get all active options for a question as tracked entities for mutation workflows.</summary>
    Task<IReadOnlyList<OnboardingAnswerOption>> GetTrackedByQuestionAsync(
        Guid questionId,
        CancellationToken ct = default
    );

    /// <summary>Get an option with its Conditions eagerly loaded.</summary>
    Task<OnboardingAnswerOption?> GetWithConditionsAsync(
        Guid optionId,
        CancellationToken ct = default
    );

    /// <summary>Find option by stable Value slug within a question.</summary>
    Task<OnboardingAnswerOption?> GetByValueAsync(
        Guid questionId,
        string value,
        CancellationToken ct = default
    );
}
