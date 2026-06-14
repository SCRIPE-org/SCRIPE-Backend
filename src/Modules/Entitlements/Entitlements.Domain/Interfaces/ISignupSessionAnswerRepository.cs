using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository contract for managing SignupSessionAnswer domain entities.
/// </summary>
public interface ISignupSessionAnswerRepository : IRepository<SignupSessionAnswer, Guid>
{
    /// <summary>Get all answers recorded for a given signup session reference string.</summary>
    Task<IReadOnlyList<SignupSessionAnswer>> GetBySessionRefAsync(
        string sessionRef,
        CancellationToken ct = default
    );

    /// <summary>Atomically insert or update a single answer identified by sessionRef + questionKey, writing the supplied valueJson and answeredAt timestamp.</summary>
    Task UpsertAnswerAsync(
        string sessionRef,
        string questionKey,
        string valueJson,
        DateTime answeredAt,
        CancellationToken ct = default
    );
}
