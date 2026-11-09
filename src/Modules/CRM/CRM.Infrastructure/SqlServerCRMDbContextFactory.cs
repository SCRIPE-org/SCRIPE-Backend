using Core.Infrastructure.Database;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure;

/// <summary>
/// SQL Server design-time factory for <see cref="SqlServerCRMDbContext"/>.
/// </summary>
public class SqlServerCRMDbContextFactory : BaseCRMDbContextFactory<SqlServerCRMDbContext>
{
    /// <inheritdoc />
    protected override string ProviderName => DatabaseProvider.SqlServer.ToString();

    /// <inheritdoc />
    protected override void ConfigureOptions(
        DbContextOptionsBuilder optionsBuilder,
        string connectionString
    )
    {
        optionsBuilder.UseSqlServer(
            connectionString,
            o => o.MigrationsAssembly(typeof(SqlServerCRMDbContext).Assembly.GetName().Name)
        );
    }
}
