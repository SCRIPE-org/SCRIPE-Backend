using Core.Domain.Abstractions;

namespace Venue.Application.Abstractions;

/// <summary>
/// Sovereign Venue module Unit of Work.
/// Ensures all venue, facility, resource, and reservation handlers commit strictly to the VenueDbContext.
/// </summary>
public interface IVenueUnitOfWork : IUnitOfWork
{
    /// <summary>
    /// Attaches an explicit original optimistic concurrency <paramref name="rowVersion"/> to <paramref name="entity"/>.
    /// </summary>
    /// <typeparam name="TEntity">Tracked entity type.</typeparam>
    /// <param name="entity">Entity instance whose original row version should be configured.</param>
    /// <param name="rowVersion">Concurrency token supplied by the caller.</param>
    void SetOriginalRowVersion<TEntity>(TEntity entity, byte[] rowVersion)
        where TEntity : class;

    /// <summary>Discards pending tracked writes after a failed atomic receipt commit.</summary>
    void ClearTrackingAfterFailedSave();
}
