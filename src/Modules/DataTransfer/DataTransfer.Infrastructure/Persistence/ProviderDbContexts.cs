using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace DataTransfer.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for DataTransfer module.
/// </summary>
public sealed class SqlServerDataTransferDbContext : DataTransferDbContext
{
    public SqlServerDataTransferDbContext(
        DbContextOptions<SqlServerDataTransferDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for DataTransfer module.
/// </summary>
public sealed class OracleDataTransferDbContext : DataTransferDbContext
{
    public OracleDataTransferDbContext(
        DbContextOptions<OracleDataTransferDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for DataTransfer module.
/// </summary>
public sealed class PostgreSqlDataTransferDbContext : DataTransferDbContext
{
    public PostgreSqlDataTransferDbContext(
        DbContextOptions<PostgreSqlDataTransferDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
