
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for Entitlements module.
/// </summary>
public sealed class SqlServerEntitlementsDbContext : EntitlementsDbContext
{
    public SqlServerEntitlementsDbContext(
        DbContextOptions<SqlServerEntitlementsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for Entitlements module.
/// </summary>
public sealed class OracleEntitlementsDbContext : EntitlementsDbContext
{
    public OracleEntitlementsDbContext(
        DbContextOptions<OracleEntitlementsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for Entitlements module.
/// </summary>
public sealed class PostgreSqlEntitlementsDbContext : EntitlementsDbContext
{
    public PostgreSqlEntitlementsDbContext(
        DbContextOptions<PostgreSqlEntitlementsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
