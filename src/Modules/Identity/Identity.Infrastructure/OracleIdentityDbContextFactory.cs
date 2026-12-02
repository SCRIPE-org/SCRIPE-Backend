using Core.Infrastructure.Database;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure;

/// <summary>
/// Design-time EF Core factory for <see cref="OracleIdentityDbContext"/>.
/// </summary>
public class OracleIdentityDbContextFactory : BaseIdentityDbContextFactory<OracleIdentityDbContext>
{
    /// <inheritdoc />
    protected override string ProviderName => DatabaseProvider.Oracle.ToString();

    /// <inheritdoc />
    protected override void ConfigureOptions(
        DbContextOptionsBuilder optionsBuilder,
        string connectionString
    )
    {
        optionsBuilder.UseOracle(
            connectionString,
            o =>
            {
                o.MigrationsAssembly(typeof(OracleIdentityDbContext).Assembly.GetName().Name);
                o.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion19);
            }
        );
    }
}
