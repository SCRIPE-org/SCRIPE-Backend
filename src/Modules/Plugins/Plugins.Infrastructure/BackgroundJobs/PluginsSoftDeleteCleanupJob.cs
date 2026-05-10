using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Plugins.Infrastructure.Persistence;

namespace Plugins.Infrastructure.BackgroundJobs;

public class PluginsSoftDeleteCleanupJob : SoftDeleteCleanupJob<PluginsDbContext>
{
    public PluginsSoftDeleteCleanupJob(
        PluginsDbContext context,
        IOptions<SoftDeleteCleanupOptions> options,
        ILogger<PluginsSoftDeleteCleanupJob> logger)
        : base(context, options, logger)
    {
    }

    public override string JobId => "plugins-soft-delete-cleanup";
}
