using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace FacilityOperations.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for FacilityOperations module.
/// </summary>
public sealed class SqlServerFacilityOperationsDbContext : FacilityOperationsDbContext
{
    public SqlServerFacilityOperationsDbContext(
        DbContextOptions<SqlServerFacilityOperationsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for FacilityOperations module.
/// </summary>
public sealed class OracleFacilityOperationsDbContext : FacilityOperationsDbContext
{
    public OracleFacilityOperationsDbContext(
        DbContextOptions<OracleFacilityOperationsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for FacilityOperations module.
/// </summary>
public sealed class PostgreSqlFacilityOperationsDbContext : FacilityOperationsDbContext
{
    public PostgreSqlFacilityOperationsDbContext(
        DbContextOptions<PostgreSqlFacilityOperationsDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
