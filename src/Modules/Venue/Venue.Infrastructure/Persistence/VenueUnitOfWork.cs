using Core.Infrastructure.Persistence;
using Venue.Application.Abstractions;

namespace Venue.Infrastructure.Persistence;

/// <summary>
/// Unit of work implementation for the sovereign Venue module.
/// </summary>
[Obsolete]
public sealed class VenueUnitOfWork : UnitOfWork, IVenueUnitOfWork, IFacilityOperationsUnitOfWork, IResourceSchedulingBookingUnitOfWork
{
    private readonly VenueDbContext _dbContext;

    public VenueUnitOfWork(VenueDbContext dbContext) : base(dbContext)
    {
        _dbContext = dbContext;
    }

    public void SetOriginalRowVersion<TEntity>(TEntity entity, byte[] rowVersion) where TEntity : class
    {
        _dbContext.Entry(entity).Property("RowVersion").OriginalValue = rowVersion;
    }

    public void ClearTrackingAfterFailedSave() => _dbContext.ChangeTracker.Clear();
}
