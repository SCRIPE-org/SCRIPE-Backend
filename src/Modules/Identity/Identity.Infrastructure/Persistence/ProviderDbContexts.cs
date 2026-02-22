using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for Identity module.
/// </summary>
public sealed class SqlServerIdentityDbContext : IdentityDbContext
{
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
    public PostgreSqlIdentityDbContext(
        DbContextOptions<PostgreSqlIdentityDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }
}
