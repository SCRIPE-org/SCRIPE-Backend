using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Plugins.Infrastructure.Persistence;

/// <summary>SQL Server-specific DbContext for the Plugins module.</summary>
public sealed class SqlServerPluginsDbContext : PluginsDbContext
{
    public SqlServerPluginsDbContext(
        DbContextOptions<SqlServerPluginsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>Oracle-specific DbContext for the Plugins module.</summary>
public sealed class OraclePluginsDbContext : PluginsDbContext
{
    public OraclePluginsDbContext(
        DbContextOptions<OraclePluginsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>PostgreSQL-specific DbContext for the Plugins module.</summary>
public sealed class PostgreSqlPluginsDbContext : PluginsDbContext
{
    public PostgreSqlPluginsDbContext(
        DbContextOptions<PostgreSqlPluginsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
