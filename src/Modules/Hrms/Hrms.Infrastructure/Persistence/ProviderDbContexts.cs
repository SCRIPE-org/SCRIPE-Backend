using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for Hrms module.
/// </summary>
public sealed class SqlServerHrmsDbContext : HrmsDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    public SqlServerHrmsDbContext(
        DbContextOptions<SqlServerHrmsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for Hrms module.
/// </summary>
public sealed class OracleHrmsDbContext : HrmsDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    public OracleHrmsDbContext(
        DbContextOptions<OracleHrmsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for Hrms module.
/// </summary>
public sealed class PostgreSqlHrmsDbContext : HrmsDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    public PostgreSqlHrmsDbContext(
        DbContextOptions<PostgreSqlHrmsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
