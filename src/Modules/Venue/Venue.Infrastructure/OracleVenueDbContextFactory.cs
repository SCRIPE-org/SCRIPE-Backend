using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure;

/// <summary>
/// Design-time factory for <see cref="OracleVenueDbContext"/> used during Oracle migrations.
/// </summary>
public class OracleVenueDbContextFactory : BaseVenueDbContextFactory<OracleVenueDbContext>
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
                o.MigrationsAssembly(typeof(OracleVenueDbContext).Assembly.GetName().Name);
                o.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion19);
            }
        );
    }
}
