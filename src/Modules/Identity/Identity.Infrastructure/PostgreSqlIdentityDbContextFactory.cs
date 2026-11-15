using Core.Infrastructure.Database;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure;

/// <summary>
/// Design-time EF Core factory for <see cref="PostgreSqlIdentityDbContext"/>.
/// </summary>
public class PostgreSqlIdentityDbContextFactory
    : BaseIdentityDbContextFactory<PostgreSqlIdentityDbContext>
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
            o => o.MigrationsAssembly(typeof(PostgreSqlIdentityDbContext).Assembly.GetName().Name)
        );
    }
}
