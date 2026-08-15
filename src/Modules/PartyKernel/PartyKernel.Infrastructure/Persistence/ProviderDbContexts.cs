using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace PartyKernel.Infrastructure.Persistence;

/// <summary>
/// SQL Server specific DbContext for PartyKernel module.
/// </summary>
public sealed class SqlServerPartyKernelDbContext : PartyKernelDbContext
{
    public SqlServerPartyKernelDbContext(
        DbContextOptions<SqlServerPartyKernelDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// Oracle specific DbContext for PartyKernel module.
/// </summary>
public sealed class OraclePartyKernelDbContext : PartyKernelDbContext
{
    public OraclePartyKernelDbContext(
        DbContextOptions<OraclePartyKernelDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

/// <summary>
/// PostgreSQL specific DbContext for PartyKernel module.
/// </summary>
public sealed class PostgreSqlPartyKernelDbContext : PartyKernelDbContext
{
    public PostgreSqlPartyKernelDbContext(
        DbContextOptions<PostgreSqlPartyKernelDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
