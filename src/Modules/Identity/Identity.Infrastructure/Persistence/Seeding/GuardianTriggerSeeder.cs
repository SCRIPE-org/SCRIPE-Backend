using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Ensures guardian triggers exist conditionally based on the database provider.
/// </summary>
public static partial class GuardianTriggerSeeder
{
    /// <summary>
    /// Ensures required database guardian triggers exist for the active provider.
    /// </summary>
    /// <param name="context">The Identity database context.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task representing the asynchronous trigger provisioning operation.</returns>
    public static async Task EnsureAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        logger.LogDebug("Ensuring guardian triggers exist...");

        if (context.Database.IsOracle())
        {
            await EnsureOracleAsync(context, logger, ct);
        }
        else if (context.Database.IsSqlServer())
        {
            await EnsureSqlServerAsync(context, ct);
        }
        else if (context.Database.ProviderName?.Contains("Npgsql") == true)
        {
            await EnsurePostgreSqlAsync(context, ct);
        }
        else if (context.Database.ProviderName?.Contains("Sqlite") == true)
        {
            await EnsureSqliteAsync(context, ct);
        }
        else if (
            context.Database.ProviderName?.Contains("MySql") == true
            || context.Database.ProviderName?.Contains("Pomelo") == true
        )
        {
            await EnsureMySqlAsync(context, ct);
        }
        else
        {
            logger.LogWarning(
                "Guardian triggers are not implemented for provider {Provider}",
                context.Database.ProviderName
            );
        }

        logger.LogDebug("Guardian triggers ensured successfully");
    }
}
