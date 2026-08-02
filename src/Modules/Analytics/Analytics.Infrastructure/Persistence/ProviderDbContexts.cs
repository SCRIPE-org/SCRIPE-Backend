using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Analytics.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for Analytics module.
/// </summary>
public sealed class SqlServerAnalyticsDbContext : AnalyticsDbContext
{
    public SqlServerAnalyticsDbContext(
        DbContextOptions<SqlServerAnalyticsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for Analytics module.
/// </summary>
public sealed class OracleAnalyticsDbContext : AnalyticsDbContext
{
    public OracleAnalyticsDbContext(
        DbContextOptions<OracleAnalyticsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for Analytics module.
/// </summary>
public sealed class PostgreSqlAnalyticsDbContext : AnalyticsDbContext
{
    public PostgreSqlAnalyticsDbContext(
        DbContextOptions<PostgreSqlAnalyticsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
