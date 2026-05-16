using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Plugins.Infrastructure.Persistence;

namespace Plugins.Infrastructure.BackgroundJobs;

/// <summary>
/// Permanently removes soft-deleted plugin entities that exceed the configured
/// retention period. Inherits scheduling and logic from SoftDeleteCleanupJob.
/// </summary>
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
