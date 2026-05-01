using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Compliance.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for Compliance module.
/// </summary>
public sealed class SqlServerComplianceDbContext : ComplianceDbContext
{
    public SqlServerComplianceDbContext(
        DbContextOptions<SqlServerComplianceDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for Compliance module.
/// </summary>
public sealed class OracleComplianceDbContext : ComplianceDbContext
{
    public OracleComplianceDbContext(
        DbContextOptions<OracleComplianceDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for Compliance module.
/// </summary>
public sealed class PostgreSqlComplianceDbContext : ComplianceDbContext
{
    public PostgreSqlComplianceDbContext(
        DbContextOptions<PostgreSqlComplianceDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
