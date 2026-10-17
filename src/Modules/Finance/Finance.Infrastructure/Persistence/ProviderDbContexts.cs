using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for Finance module.
/// </summary>
public sealed class SqlServerFinanceDbContext : FinanceDbContext
{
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
    // Finance's PostgreSQL outbox/inbox tables are owned by the Finance migrations.
    // Keep the Core startup initializer from becoming a second schema owner.
    protected override bool IncludeOutboxInMigrations => true;

    public PostgreSqlFinanceDbContext(
        DbContextOptions<PostgreSqlFinanceDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }

}
