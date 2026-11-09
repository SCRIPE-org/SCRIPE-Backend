using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Signup Session Answer Repository component within the identity, billing, or system layers.
/// </summary>
public class SignupSessionAnswerRepository
    : Repository<SignupSessionAnswer, Guid>,
        ISignupSessionAnswerRepository
{
    public SignupSessionAnswerRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<SignupSessionAnswer>> GetBySessionRefAsync(
        string sessionRef,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(a => a.SignupSessionRef == sessionRef && !a.IsDeleted)
            .ToListAsync(ct);
    }

    public async Task UpsertAnswerAsync(
        string sessionRef,
        string questionKey,
        string valueJson,
        DateTime answeredAt,
        CancellationToken ct = default
    )
    {
        var existing = await AsQueryable()
            .FirstOrDefaultAsync(
                a =>
                    a.SignupSessionRef == sessionRef
                    && a.QuestionKey == questionKey
                    && !a.IsDeleted,
                ct
            );

        if (existing is not null)
        {
            existing.ValueJson = valueJson;
            existing.AnsweredAt = answeredAt;
        }
        else
        {
            var answer = new SignupSessionAnswer
            {
                SignupSessionRef = sessionRef,
                QuestionKey = questionKey,
                ValueJson = valueJson,
                AnsweredAt = answeredAt,
            };
            await AddAsync(answer, ct);
        }
    }
}
