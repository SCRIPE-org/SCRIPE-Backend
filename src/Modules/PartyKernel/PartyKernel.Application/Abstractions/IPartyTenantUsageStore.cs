namespace PartyKernel.Application.Abstractions;

/// <summary>
/// Tracks active Party roots for quota enforcement. Reservations are persisted with the Party
/// mutation by the same PartyKernel DbContext and SaveChanges transaction.
/// </summary>
public interface IPartyTenantUsageStore
{
    /// <summary>Atomically stages one usage slot when the tenant is below its effective maximum.</summary>
    Task<bool> TryReserveAsync(Guid tenantId, int maximum, CancellationToken ct = default);

    /// <summary>Stages release of one active Party slot; call in the root soft-delete unit of work.</summary>
    Task ReleaseAsync(Guid tenantId, CancellationToken ct = default);
}
