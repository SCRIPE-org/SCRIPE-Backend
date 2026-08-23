using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence;

/// <summary>
/// /// CustomFields module database context.
/// /// NOTE: Audit logs and notifications are centralized in the Identity module.
/// /// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
/// /// </summary>
public abstract class CustomFieldsDbContext : BaseDbContext
{
    public CustomFieldsDbContext(
    DbContextOptions options,
    DatabaseOptions databaseOptions,
    ICurrentUser? currentUser = null)
    : base(options, databaseOptions, currentUser)
    {
    }

    /// <summary>
    /// Override schema - null means use provider default (dbo for SQL Server).
    /// Set to a specific value if this module uses a custom schema.
    /// </summary>
    protected override string? Schema => null;

    // ── DbSets ──────────────────────────────────────────────
    public DbSet<CustomField> CustomFields => Set<CustomField>();
    public DbSet<CustomFieldValue> CustomFieldValues => Set<CustomFieldValue>();
    public DbSet<FieldDefinition> FieldDefinitions => Set<FieldDefinition>();
    public DbSet<FieldVersion> FieldVersions => Set<FieldVersion>();
    public DbSet<FieldOption> FieldOptions => Set<FieldOption>();
    public DbSet<FieldGroup> FieldGroups => Set<FieldGroup>();
    public DbSet<FieldVisibilityRule> FieldVisibilityRules => Set<FieldVisibilityRule>();
    public DbSet<EntityFieldValue> EntityFieldValues => Set<EntityFieldValue>();
    public DbSet<EntityFieldValueOption> EntityFieldValueOptions => Set<EntityFieldValueOption>();
    public DbSet<ExtensibleEntityType> ExtensibleEntityTypes => Set<ExtensibleEntityType>();
    public DbSet<OptionSet> OptionSets => Set<OptionSet>();
    public DbSet<OptionSetVersion> OptionSetVersions => Set<OptionSetVersion>();
    public DbSet<OptionSetItem> OptionSetItems => Set<OptionSetItem>();
    public DbSet<FieldValueSnapshot> FieldValueSnapshots => Set<FieldValueSnapshot>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CustomFieldsDbContext).Assembly);
        // The base tenant filter admits TenantId=null rows in tenant context.
        // Custom fields refine that rule: only explicitly global platform
        // definitions are inherited; platform-only definitions stay private.
        modelBuilder.Entity<CustomField>().HasQueryFilter(field =>
            CurrentTenantId == null
            || field.TenantId != null
            || field.IsGloballyAvailable);
        // Tenant isolation: apply the global TenantId query filter to all tenant-aware
        // entities (matches every mature module; CustomField owns tenant data).
        ApplyTenantFilters(modelBuilder);
    }
}