using Core.Domain.Abstractions;
using Venue.Application.Abstractions;

namespace Venue.Application.Abstractions;

/// <summary>
/// Backward-compatible Unit of Work interface pointing to IVenueUnitOfWork.
/// </summary>
[Obsolete("Use IVenueUnitOfWork directly.")]
public interface IResourceSchedulingBookingUnitOfWork : IVenueUnitOfWork
{
}