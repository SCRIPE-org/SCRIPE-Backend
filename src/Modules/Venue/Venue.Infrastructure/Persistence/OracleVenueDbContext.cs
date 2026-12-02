using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Venue.Infrastructure.Persistence;

/// <summary>
/// Oracle specific DbContext for the sovereign Venue module.
/// </summary>
public sealed class OracleVenueDbContext : VenueDbContext
{
    /// <summary>Gets whether transactional outbox tables are included in migrations for this provider context.</summary>
    protected override bool IncludeOutboxInMigrations => true;

    /// <summary>
    /// Initializes a new instance of the <see cref="OracleVenueDbContext"/> class.
    /// </summary>
    /// <param name="options">Configured EF Core DbContext options.</param>
    /// <param name="databaseOptions">Module database configuration options.</param>
    /// <param name="currentUser">Optional current user accessor for audit metadata and tenant resolution.</param>
    public OracleVenueDbContext(
        DbContextOptions<OracleVenueDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }
}
