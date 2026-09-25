using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Venue.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for Venue module.
/// </summary>
public sealed class SqlServerVenueDbContext : VenueDbContext
{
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
    public PostgreSqlVenueDbContext(
        DbContextOptions<PostgreSqlVenueDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
