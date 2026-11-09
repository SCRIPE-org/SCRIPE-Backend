using Core.Infrastructure.Database;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure;

/// <summary>
/// PostgreSQL design-time factory for <see cref="PostgreSqlCRMDbContext"/>.
/// </summary>
public class PostgreSqlCRMDbContextFactory : BaseCRMDbContextFactory<PostgreSqlCRMDbContext>
{
    /// <inheritdoc />
    protected override string ProviderName => DatabaseProvider.PostgreSql.ToString();

    /// <inheritdoc />
    protected override void ConfigureOptions(
        DbContextOptionsBuilder optionsBuilder,
        string connectionString
    )
    {
        optionsBuilder.UseNpgsql(
            connectionString,
            o => o.MigrationsAssembly(typeof(PostgreSqlCRMDbContext).Assembly.GetName().Name)
        );
    }
}
