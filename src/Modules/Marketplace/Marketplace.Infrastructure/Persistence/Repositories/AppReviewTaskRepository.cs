using Core.Infrastructure.Persistence;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;

namespace Marketplace.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository implementation for <see cref="AppReviewTask"/> entities.
/// Inherits standard CRUD from the base Repository. No custom queries required —
/// review tasks are always loaded via the AppSubmission aggregate root.
/// </summary>
public class AppReviewTaskRepository : Repository<AppReviewTask, Guid>, IAppReviewTaskRepository
{
    /// <summary>Initializes the repository with the Marketplace database context.</summary>
    public AppReviewTaskRepository(MarketplaceDbContext context)
        : base(context) { }
}
