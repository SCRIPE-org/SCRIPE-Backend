using Core.Infrastructure.Persistence;
using Venue.Application.Abstractions;

namespace Venue.Infrastructure.Persistence;

/// <summary>
/// Unit of work implementation for the sovereign Venue module.
/// </summary>
public sealed class VenueUnitOfWork : UnitOfWork, IVenueUnitOfWork
{
    private readonly VenueDbContext _dbContext;

    /// <summary>
    /// Initializes a new instance of the <see cref="VenueUnitOfWork"/> class.
    /// </summary>
    /// <param name="dbContext">The Venue module DbContext.</param>
    public VenueUnitOfWork(VenueDbContext dbContext)
        : base(dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public void SetOriginalRowVersion<TEntity>(TEntity entity, byte[] rowVersion)
        where TEntity : class
    {
        _dbContext.Entry(entity).Property("RowVersion").OriginalValue = rowVersion;
    }

    /// <inheritdoc />
    public void ClearTrackingAfterFailedSave() => _dbContext.ChangeTracker.Clear();
}
