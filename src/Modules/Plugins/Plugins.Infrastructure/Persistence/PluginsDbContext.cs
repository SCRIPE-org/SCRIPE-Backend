using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Plugins.Domain.Entities;

namespace Plugins.Infrastructure.Persistence;

/// <summary>
/// Abstract EF Core DbContext for the Plugins module. Exposes DbSets for all plugin
/// entities and applies entity configurations from the Infrastructure assembly.
/// </summary>
public abstract class PluginsDbContext : BaseDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    protected PluginsDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "Plugins";

    /// <summary>
    /// Dedicated schema for the Plugins module (default: "plugins").
    /// </summary>
    protected override string? Schema => base.Schema ?? "plugins";

    public DbSet<PluginDefinition> PluginDefinitions => Set<PluginDefinition>();
    public DbSet<PluginVersion> PluginVersions => Set<PluginVersion>();
    public DbSet<PluginInstallation> PluginInstallations => Set<PluginInstallation>();
    public DbSet<PluginPermissionGrant> PluginPermissionGrants => Set<PluginPermissionGrant>();
    public DbSet<PluginDataStore> PluginDataStores => Set<PluginDataStore>();
    public DbSet<PluginApiKey> PluginApiKeys => Set<PluginApiKey>();
    public DbSet<PluginWebhookSubscription> PluginWebhookSubscriptions =>
        Set<PluginWebhookSubscription>();
    public DbSet<PluginExecutionLog> PluginExecutionLogs => Set<PluginExecutionLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PluginsDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}
