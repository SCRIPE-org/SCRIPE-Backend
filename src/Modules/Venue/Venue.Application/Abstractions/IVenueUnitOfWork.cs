using Core.Domain.Abstractions;

namespace Venue.Application.Abstractions;

/// <summary>
/// Sovereign Venue module Unit of Work.
/// Ensures all venue, facility, resource, and reservation handlers commit strictly to the VenueDbContext.
/// </summary>
public interface IVenueUnitOfWork : IUnitOfWork
{
    void SetOriginalRowVersion<TEntity>(TEntity entity, byte[] rowVersion)
        where TEntity : class;

    /// <summary>Discards pending tracked writes after a failed atomic receipt commit.</summary>
    void ClearTrackingAfterFailedSave();
}
