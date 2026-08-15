using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace OrganizationCore.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for OrganizationCore module.
/// </summary>
public sealed class SqlServerOrganizationCoreDbContext : OrganizationCoreDbContext
{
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
    public PostgreSqlOrganizationCoreDbContext(
        DbContextOptions<PostgreSqlOrganizationCoreDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
