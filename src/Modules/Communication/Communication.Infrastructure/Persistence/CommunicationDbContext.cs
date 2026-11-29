using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Communication.Infrastructure.Persistence;

/// <summary>
/// Communication module database context.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
/// </summary>
public abstract class CommunicationDbContext : BaseDbContext
{
    protected CommunicationDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "Communication";

    /// <summary>
    /// Dedicated schema for the Communication module (default: "communication").
    /// </summary>
    protected override string? Schema => base.Schema ?? "communication";

    /// <summary>
    /// Communication owns outbox and inbox schema through its provider migrations.
    /// Core's startup initializer must not act as this module's schema owner.
    /// </summary>
    protected override bool IncludeOutboxInMigrations => true;

    public DbSet<Core.Domain.Entities.MessageTemplate> MessageTemplates =>
        Set<Core.Domain.Entities.MessageTemplate>();
    public DbSet<Communication.Domain.Entities.MessageTemplateVersion> MessageTemplateVersions =>
        Set<Communication.Domain.Entities.MessageTemplateVersion>();
    public DbSet<Core.Domain.Entities.SentEmailLog> SentEmailLogs =>
        Set<Core.Domain.Entities.SentEmailLog>();
    public DbSet<Communication.Domain.Entities.SentSmsLog> SentSmsLogs =>
        Set<Communication.Domain.Entities.SentSmsLog>();
    public DbSet<Communication.Domain.Entities.ChannelConfiguration> ChannelConfigurations =>
        Set<Communication.Domain.Entities.ChannelConfiguration>();
    public DbSet<Communication.Domain.Entities.DeliveryAttempt> DeliveryAttempts =>
        Set<Communication.Domain.Entities.DeliveryAttempt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CommunicationDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}
