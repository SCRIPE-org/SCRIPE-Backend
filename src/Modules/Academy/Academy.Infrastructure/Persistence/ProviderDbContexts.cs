using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Academy.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for Academy module.
/// </summary>
public sealed class SqlServerAcademyDbContext : AcademyDbContext
{
    public SqlServerAcademyDbContext(
        DbContextOptions<SqlServerAcademyDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for Academy module.
/// </summary>
public sealed class OracleAcademyDbContext : AcademyDbContext
{
    public OracleAcademyDbContext(
        DbContextOptions<OracleAcademyDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for Academy module.
/// </summary>
public sealed class PostgreSqlAcademyDbContext : AcademyDbContext
{
    public PostgreSqlAcademyDbContext(
        DbContextOptions<PostgreSqlAcademyDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
