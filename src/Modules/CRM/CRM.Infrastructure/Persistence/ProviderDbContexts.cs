using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for CRM module.
/// </summary>
public sealed class SqlServerCRMDbContext : CRMDbContext
{
    public SqlServerCRMDbContext(
        DbContextOptions<SqlServerCRMDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for CRM module.
/// </summary>
public sealed class OracleCRMDbContext : CRMDbContext
{
    public OracleCRMDbContext(
        DbContextOptions<OracleCRMDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for CRM module.
/// </summary>
public sealed class PostgreSqlCRMDbContext : CRMDbContext
{
    public PostgreSqlCRMDbContext(
        DbContextOptions<PostgreSqlCRMDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
