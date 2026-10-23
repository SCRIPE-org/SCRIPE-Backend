using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace OrganizationCore.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for OrganizationCore module.
/// </summary>
public sealed class SqlServerOrganizationCoreDbContext : OrganizationCoreDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    public SqlServerOrganizationCoreDbContext(
        DbContextOptions<SqlServerOrganizationCoreDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for OrganizationCore module.
/// </summary>
public sealed class OracleOrganizationCoreDbContext : OrganizationCoreDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    public OracleOrganizationCoreDbContext(
        DbContextOptions<OracleOrganizationCoreDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for OrganizationCore module.
/// </summary>
public sealed class PostgreSqlOrganizationCoreDbContext : OrganizationCoreDbContext
{
    // OrganizationCore's PostgreSQL migrations own the module's outbox/inbox schema.
    // Keep the Core startup initializer from becoming a second schema owner.
    protected override bool IncludeOutboxInMigrations => true;

    public PostgreSqlOrganizationCoreDbContext(
        DbContextOptions<PostgreSqlOrganizationCoreDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
