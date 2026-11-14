using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using DataTransfer.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DataTransfer.Infrastructure.Persistence;

/// <summary>
    /// /// DataTransfer module database context.
    /// /// NOTE: Audit logs and notifications are centralized in the Identity module.
    /// /// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
    /// /// </summary>
public abstract class DataTransferDbContext : BaseDbContext
{
public DataTransferDbContext(
DbContextOptions options,
DatabaseOptions databaseOptions,
ICurrentUser? currentUser = null)
: base(options, databaseOptions, currentUser)
{
}

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "DataTransfer";

    /// <summary>
    /// Dedicated schema for the DataTransfer module (default: "datatransfer").
    /// </summary>
    protected override string? Schema => base.Schema ?? "datatransfer";

    /// <summary>
    /// ADR-011 assigns module provider migrations ownership of the shared Outbox/Inbox entities
    /// mapped by BaseDbContext. Keep this enabled for every generated module context.
    /// </summary>
    protected override bool IncludeOutboxInMigrations => true;

    public DbSet<DataTransferJob> Jobs => Set<DataTransferJob>();
    public DbSet<SavedMappingPreset> MappingPresets => Set<SavedMappingPreset>();
    public DbSet<ExternalLegacyKeyMap> ExternalLegacyKeyMaps => Set<ExternalLegacyKeyMap>();

                protected override void OnModelCreating(ModelBuilder modelBuilder)
                {
                base.OnModelCreating(modelBuilder);
                modelBuilder.ApplyConfigurationsFromAssembly(typeof(DataTransferDbContext).Assembly);
                ApplyTenantFilters(modelBuilder);
                ApplyRowSecurityFilters(modelBuilder);
                }
                }
