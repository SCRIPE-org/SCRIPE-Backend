using Core.Infrastructure.Database;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure;

/// <summary>
/// Design-time EF Core factory for <see cref="SqlServerIdentityDbContext"/>.
/// </summary>
public class SqlServerIdentityDbContextFactory
    : BaseIdentityDbContextFactory<SqlServerIdentityDbContext>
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
            o => o.MigrationsAssembly(typeof(SqlServerIdentityDbContext).Assembly.GetName().Name)
        );
    }
}
