using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure;

/// <summary>
/// Design-time factory for <see cref="SqlServerVenueDbContext"/> used during SQL Server migrations.
/// </summary>
public class SqlServerVenueDbContextFactory : BaseVenueDbContextFactory<SqlServerVenueDbContext>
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
            o => o.MigrationsAssembly(typeof(SqlServerVenueDbContext).Assembly.GetName().Name)
        );
    }
}
