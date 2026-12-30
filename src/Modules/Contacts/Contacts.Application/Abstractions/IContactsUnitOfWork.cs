using Core.Domain.Abstractions;

namespace Contacts.Application.Abstractions;

/// <summary>
/// Module-specific Unit of Work to prevent DI collisions in multi-database architectures.
/// Ensures that Contacts module handlers strictly commit transactions to the ContactsDbContext.
/// </summary>
public interface IContactsUnitOfWork : IUnitOfWork
{
    /// <summary>
    /// Saves a Contact creation after its tenant quota reservation has been staged. A concurrency
    /// loss on the ContactTenantUsage row is returned as a stable application outcome; all other
    /// persistence failures continue to propagate.
    /// </summary>
    Task<ContactCreateSaveOutcome> SaveContactCreateChangesAsync(CancellationToken ct = default);

    /// <summary>Persists an identity/profile update and translates a Contact token race to a Result outcome.</summary>
    Task<ContactUpdateSaveOutcome> SaveContactUpdateChangesAsync(CancellationToken ct = default);
}

/// <summary>Provider-neutral result for quota-aware Contact create persistence.</summary>
public enum ContactCreateSaveOutcome
{
    Saved = 0,
    QuotaChangedConcurrently = 1,
}

/// <summary>Provider-neutral outcome for an optimistic concurrency race on a Contact identity aggregate.</summary>
public enum ContactUpdateSaveOutcome
{
    Saved = 0,
    ConcurrencyConflict = 1,
}
