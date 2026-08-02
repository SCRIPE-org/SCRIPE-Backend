using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace WorkManagement.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for WorkManagement module.
/// </summary>
public sealed class SqlServerWorkManagementDbContext : WorkManagementDbContext
{
    public SqlServerWorkManagementDbContext(
        DbContextOptions<SqlServerWorkManagementDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for WorkManagement module.
/// </summary>
public sealed class OracleWorkManagementDbContext : WorkManagementDbContext
{
    public OracleWorkManagementDbContext(
        DbContextOptions<OracleWorkManagementDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for WorkManagement module.
/// </summary>
public sealed class PostgreSqlWorkManagementDbContext : WorkManagementDbContext
{
    public PostgreSqlWorkManagementDbContext(
        DbContextOptions<PostgreSqlWorkManagementDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
