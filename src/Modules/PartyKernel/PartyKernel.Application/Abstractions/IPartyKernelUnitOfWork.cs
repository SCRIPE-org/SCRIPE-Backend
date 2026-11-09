using Core.Domain.Abstractions;

namespace PartyKernel.Application.Abstractions;

/// <summary>
/// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
/// Ensures that PartyKernel module handlers strictly commit transactions to the PartyKernelDbContext.
/// </summary>
public interface IPartyKernelUnitOfWork : IUnitOfWork
{
    /// <summary>
    /// Saves a Party creation after its tenant quota reservation has been staged. A concurrency
    /// loss on the PartyTenantUsage row is returned as a stable application outcome; all other
    /// persistence failures continue to propagate.
    /// </summary>
    Task<PartyCreateSaveOutcome> SavePartyCreateChangesAsync(CancellationToken ct = default);

    /// <summary>Persists an identity/profile update and translates a Party token race to a Result outcome.</summary>
    Task<PartyUpdateSaveOutcome> SavePartyUpdateChangesAsync(CancellationToken ct = default);
}

/// <summary>Provider-neutral result for quota-aware Party create persistence.</summary>
public enum PartyCreateSaveOutcome
{
    Saved = 0,
    QuotaChangedConcurrently = 1,
}

/// <summary>Provider-neutral outcome for an optimistic concurrency race on a Party identity aggregate.</summary>
public enum PartyUpdateSaveOutcome
{
    Saved = 0,
    ConcurrencyConflict = 1,
}
