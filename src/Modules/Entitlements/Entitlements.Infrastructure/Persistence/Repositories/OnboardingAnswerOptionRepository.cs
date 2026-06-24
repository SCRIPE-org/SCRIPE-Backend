using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Onboarding Answer Option Repository component within the identity, billing, or system layers.
/// </summary>
public class OnboardingAnswerOptionRepository
    : Repository<OnboardingAnswerOption, Guid>, IOnboardingAnswerOptionRepository
{
    public OnboardingAnswerOptionRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<OnboardingAnswerOption>> GetByQuestionAsync(
        Guid questionId,
        CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Include(o => o.Conditions)
            .Where(o => o.OnboardingQuestionId == questionId)
            .OrderBy(o => o.SortOrder)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<OnboardingAnswerOption>> GetTrackedByQuestionAsync(
        Guid questionId,
        CancellationToken ct = default)
    {
        return await AsQueryable()
            .Where(o => o.OnboardingQuestionId == questionId)
            .OrderBy(o => o.SortOrder)
            .ToListAsync(ct);
    }

    public async Task<OnboardingAnswerOption?> GetWithConditionsAsync(
        Guid optionId,
        CancellationToken ct = default)
    {
        return await AsQueryable()
            .Include(o => o.Conditions)
            .FirstOrDefaultAsync(o => o.Id == optionId, ct);
    }

    public async Task<OnboardingAnswerOption?> GetByValueAsync(
        Guid questionId,
        string value,
        CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(
                o => o.OnboardingQuestionId == questionId && o.Value == value,
                ct);
    }
}
