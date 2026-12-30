using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for Contacts module.
/// </summary>
public sealed class SqlServerContactsDbContext : ContactsDbContext
{
    public SqlServerContactsDbContext(
        DbContextOptions<SqlServerContactsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }
}

/// <summary>
/// Oracle specific DbContext for Contacts module.
/// </summary>
public sealed class OracleContactsDbContext : ContactsDbContext
{
    public OracleContactsDbContext(
        DbContextOptions<OracleContactsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }
}

/// <summary>
/// PostgreSQL specific DbContext for Contacts module.
/// </summary>
public sealed class PostgreSqlContactsDbContext : ContactsDbContext
{
    public PostgreSqlContactsDbContext(
        DbContextOptions<PostgreSqlContactsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }
}
