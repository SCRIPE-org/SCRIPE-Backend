using Core.Domain.Abstractions;
using Venue.Application.Abstractions;

namespace Venue.Application.Abstractions;

/// <summary>
/// Backward-compatible Unit of Work interface pointing to IVenueUnitOfWork.
/// </summary>
[Obsolete("Use IVenueUnitOfWork directly.")]
public interface IResourceSchedulingBookingUnitOfWork : IVenueUnitOfWork
{
    /// <summary>Discards pending tracked writes after a failed atomic receipt commit before resolving the winning replay.</summary>
    void ClearTrackingAfterFailedSave();
}
