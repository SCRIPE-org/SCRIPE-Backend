using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Media.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for Media module.
/// </summary>
public sealed class SqlServerMediaDbContext : MediaDbContext
{
    public SqlServerMediaDbContext(
        DbContextOptions<SqlServerMediaDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for Media module.
/// </summary>
public sealed class OracleMediaDbContext : MediaDbContext
{
    public OracleMediaDbContext(
        DbContextOptions<OracleMediaDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for Media module.
/// </summary>
public sealed class PostgreSqlMediaDbContext : MediaDbContext
{
    public PostgreSqlMediaDbContext(
        DbContextOptions<PostgreSqlMediaDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
