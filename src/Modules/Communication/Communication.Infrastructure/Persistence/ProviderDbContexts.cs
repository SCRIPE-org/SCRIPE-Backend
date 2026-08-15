using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Communication.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for Communication module.
/// </summary>
public sealed class SqlServerCommunicationDbContext : CommunicationDbContext
{
    public SqlServerCommunicationDbContext(
        DbContextOptions<SqlServerCommunicationDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for Communication module.
/// </summary>
public sealed class OracleCommunicationDbContext : CommunicationDbContext
{
    public OracleCommunicationDbContext(
        DbContextOptions<OracleCommunicationDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for Communication module.
/// </summary>
public sealed class PostgreSqlCommunicationDbContext : CommunicationDbContext
{
    public PostgreSqlCommunicationDbContext(
        DbContextOptions<PostgreSqlCommunicationDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
