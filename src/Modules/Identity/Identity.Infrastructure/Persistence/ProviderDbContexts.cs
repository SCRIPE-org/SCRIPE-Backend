using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for Identity module.
/// </summary>
public sealed class SqlServerIdentityDbContext : IdentityDbContext
{
    // The SQL Server Identity snapshot keeps outbox/inbox in its provider migrations.
    protected override bool IncludeOutboxInMigrations => true;

    public SqlServerIdentityDbContext(
        DbContextOptions<SqlServerIdentityDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }
}

/// <summary>
/// Oracle specific DbContext for Identity module.
/// </summary>
public sealed class OracleIdentityDbContext : IdentityDbContext
{
    // The Oracle Identity snapshot keeps outbox/inbox in its provider migrations.
    protected override bool IncludeOutboxInMigrations => true;

    public OracleIdentityDbContext(
        DbContextOptions<OracleIdentityDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }
}

/// <summary>
/// PostgreSQL specific DbContext for Identity module.
/// </summary>
public sealed class PostgreSqlIdentityDbContext : IdentityDbContext
{
    // The PostgreSQL Identity snapshot excludes these tables; Core provisions them at startup.
    protected override bool IncludeOutboxInMigrations => false;

    public PostgreSqlIdentityDbContext(
        DbContextOptions<PostgreSqlIdentityDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }
}
