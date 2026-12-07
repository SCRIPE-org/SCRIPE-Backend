namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// xUnit fact attribute for live PostgreSQL Row-Level Security adversarial verification tests.
/// Requires both <see cref="RlsPostgreSqlFixture.MigratorConnectionVariable"/> and
/// <see cref="RlsPostgreSqlFixture.AppConnectionVariable"/> targeting an isolated loopback
/// scratch database with a restricted <c>scripe_app</c> role (<c>NOSUPERUSER NOBYPASSRLS</c>).
/// </summary>
public sealed class RlsPostgreSqlFactAttribute : FactAttribute
{
    public RlsPostgreSqlFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(RlsPostgreSqlFixture.MigratorConnectionVariable)
            )
            || string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(RlsPostgreSqlFixture.AppConnectionVariable)
            )
        )
        {
            Skip =
                $"Requires {RlsPostgreSqlFixture.MigratorConnectionVariable} and {RlsPostgreSqlFixture.AppConnectionVariable} pointing to an isolated loopback PostgreSQL scratch database.";
        }
    }
}

/// <summary>
/// xUnit fact attribute for live SQL Server Row-Level Security acceptance tests.
/// Requires both <see cref="RlsSqlServerFixture.MigratorConnectionVariable"/> and
/// <see cref="RlsSqlServerFixture.AppConnectionVariable"/> targeting an isolated local SQL Server
/// scratch database with a least-privilege <c>scripe_app</c> database user.
/// </summary>
public sealed class RlsSqlServerFactAttribute : FactAttribute
{
    public RlsSqlServerFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(RlsSqlServerFixture.MigratorConnectionVariable)
            )
            || string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(RlsSqlServerFixture.AppConnectionVariable)
            )
        )
        {
            Skip =
                $"Requires {RlsSqlServerFixture.MigratorConnectionVariable} and {RlsSqlServerFixture.AppConnectionVariable} pointing to an isolated local SQL Server scratch database.";
        }
    }
}

/// <summary>
/// Shared xUnit collection for live PostgreSQL dual-role RLS verification tests.
/// </summary>
[CollectionDefinition(Name)]
public sealed class RlsPostgreSqlCollection : ICollectionFixture<RlsPostgreSqlFixture>
{
    public const string Name = "RlsPostgreSqlCollection";
}

/// <summary>
/// Shared xUnit collection for live SQL Server dual-role RLS verification tests.
/// </summary>
[CollectionDefinition(Name)]
public sealed class RlsSqlServerCollection : ICollectionFixture<RlsSqlServerFixture>
{
    public const string Name = "RlsSqlServerCollection";
}
