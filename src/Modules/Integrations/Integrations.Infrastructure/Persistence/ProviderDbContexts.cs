using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Integrations.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for Integrations module.
/// </summary>
public sealed class SqlServerIntegrationsDbContext : IntegrationsDbContext
{
    public SqlServerIntegrationsDbContext(
        DbContextOptions<SqlServerIntegrationsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for Integrations module.
/// </summary>
public sealed class OracleIntegrationsDbContext : IntegrationsDbContext
{
    public OracleIntegrationsDbContext(
        DbContextOptions<OracleIntegrationsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for Integrations module.
/// </summary>
public sealed class PostgreSqlIntegrationsDbContext : IntegrationsDbContext
{
    public PostgreSqlIntegrationsDbContext(
        DbContextOptions<PostgreSqlIntegrationsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
