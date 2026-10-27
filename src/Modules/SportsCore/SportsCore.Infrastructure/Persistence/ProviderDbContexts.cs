using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace SportsCore.Infrastructure.Persistence;

public sealed class SqlServerSportsCoreDbContext : SportsCoreDbContext
{
    public SqlServerSportsCoreDbContext(
        DbContextOptions<SqlServerSportsCoreDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

public sealed class OracleSportsCoreDbContext : SportsCoreDbContext
{
    public OracleSportsCoreDbContext(
        DbContextOptions<OracleSportsCoreDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}

public sealed class PostgreSqlSportsCoreDbContext : SportsCoreDbContext
{
    public PostgreSqlSportsCoreDbContext(
        DbContextOptions<PostgreSqlSportsCoreDbContext> options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }
}
