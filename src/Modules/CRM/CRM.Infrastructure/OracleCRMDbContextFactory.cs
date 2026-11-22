using Core.Infrastructure.Database;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure;

/// <summary>
/// Oracle design-time factory for <see cref="OracleCRMDbContext"/>.
/// </summary>
public class OracleCRMDbContextFactory : BaseCRMDbContextFactory<OracleCRMDbContext>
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
                o.MigrationsAssembly(typeof(OracleCRMDbContext).Assembly.GetName().Name);
                o.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion19);
            }
        );
    }
}
