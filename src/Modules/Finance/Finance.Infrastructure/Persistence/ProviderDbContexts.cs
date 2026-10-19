using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for Finance module.
/// </summary>
public sealed class SqlServerFinanceDbContext : FinanceDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    public SqlServerFinanceDbContext(
        DbContextOptions<SqlServerFinanceDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for Finance module.
/// </summary>
public sealed class OracleFinanceDbContext : FinanceDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    public OracleFinanceDbContext(
        DbContextOptions<OracleFinanceDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for Finance module.
/// </summary>
public sealed class PostgreSqlFinanceDbContext : FinanceDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    public PostgreSqlFinanceDbContext(
        DbContextOptions<PostgreSqlFinanceDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }

}
