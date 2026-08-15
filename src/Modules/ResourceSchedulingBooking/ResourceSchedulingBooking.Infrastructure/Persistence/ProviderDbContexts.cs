using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace ResourceSchedulingBooking.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for ResourceSchedulingBooking module.
/// </summary>
public sealed class SqlServerResourceSchedulingBookingDbContext : ResourceSchedulingBookingDbContext
{
    public SqlServerResourceSchedulingBookingDbContext(
        DbContextOptions<SqlServerResourceSchedulingBookingDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for ResourceSchedulingBooking module.
/// </summary>
public sealed class OracleResourceSchedulingBookingDbContext : ResourceSchedulingBookingDbContext
{
    public OracleResourceSchedulingBookingDbContext(
        DbContextOptions<OracleResourceSchedulingBookingDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for ResourceSchedulingBooking module.
/// </summary>
public sealed class PostgreSqlResourceSchedulingBookingDbContext : ResourceSchedulingBookingDbContext
{
    public PostgreSqlResourceSchedulingBookingDbContext(
        DbContextOptions<PostgreSqlResourceSchedulingBookingDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
