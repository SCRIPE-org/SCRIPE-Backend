namespace Contacts.Application.Abstractions;

/// <summary>
/// Tracks active Contact roots for quota enforcement. Reservations are persisted with the Contact
/// mutation by the same Contacts DbContext and SaveChanges transaction.
/// </summary>
public interface IContactTenantUsageStore
{
    /// <summary>Atomically stages one usage slot when the tenant is below its effective maximum.</summary>
    Task<bool> TryReserveAsync(Guid tenantId, int maximum, CancellationToken ct = default);

    /// <summary>Stages release of one active Contact slot; call in the root soft-delete unit of work.</summary>
    Task ReleaseAsync(Guid tenantId, CancellationToken ct = default);
}
