using Core.Infrastructure.Persistence;
using Venue.Application.Abstractions;

namespace Venue.Infrastructure.Persistence;

/// <summary>
/// Unit of work implementation for the sovereign Venue module.
/// </summary>
public sealed class VenueUnitOfWork : UnitOfWork, IVenueUnitOfWork, IFacilityOperationsUnitOfWork, IResourceSchedulingBookingUnitOfWork
{
    public VenueUnitOfWork(VenueDbContext dbContext) : base(dbContext)
    {
    }
}
