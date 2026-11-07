using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Core.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for Core shared infrastructure.
/// </summary>
public sealed class SqlServerCoreDbContext : CoreDbContext
{
    public SqlServerCoreDbContext(
        DbContextOptions<SqlServerCoreDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for Core shared infrastructure.
/// </summary>
public sealed class OracleCoreDbContext : CoreDbContext
{
    public OracleCoreDbContext(
        DbContextOptions<OracleCoreDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for Core shared infrastructure.
/// </summary>
public sealed class PostgreSqlCoreDbContext : CoreDbContext
{
    public PostgreSqlCoreDbContext(
        DbContextOptions<PostgreSqlCoreDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
