using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Venue.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for Venue module.
/// </summary>
public sealed class SqlServerVenueDbContext : VenueDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    public SqlServerVenueDbContext(
        DbContextOptions<SqlServerVenueDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for Venue module.
/// </summary>
public sealed class OracleVenueDbContext : VenueDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    public OracleVenueDbContext(
        DbContextOptions<OracleVenueDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for Venue module.
/// </summary>
public sealed class PostgreSqlVenueDbContext : VenueDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    public PostgreSqlVenueDbContext(
        DbContextOptions<PostgreSqlVenueDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
