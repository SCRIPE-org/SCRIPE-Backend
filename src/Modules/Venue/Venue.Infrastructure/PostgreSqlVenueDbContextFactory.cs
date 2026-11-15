using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure;

/// <summary>
/// Design-time factory for <see cref="PostgreSqlVenueDbContext"/> used during PostgreSQL migrations.
/// </summary>
public class PostgreSqlVenueDbContextFactory : BaseVenueDbContextFactory<PostgreSqlVenueDbContext>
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
            o => o.MigrationsAssembly(typeof(PostgreSqlVenueDbContext).Assembly.GetName().Name)
        );
    }
}
