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
    protected override bool IncludeOutboxInMigrations => true;

    public CustomFieldsDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "CustomFields";

    /// <summary>
    /// Dedicated schema for the CustomFields module (default: "customfields").
    /// </summary>
    protected override string? Schema => base.Schema ?? "customfields";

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
    public DbSet<CustomFieldTenantEncryptionKey> CustomFieldTenantEncryptionKeys =>
        Set<CustomFieldTenantEncryptionKey>();
    public DbSet<CustomFieldMigrationSession> CustomFieldMigrationSessions =>
        Set<CustomFieldMigrationSession>();
    public DbSet<CustomFieldEncryptionAuditLog> CustomFieldEncryptionAuditLogs =>
        Set<CustomFieldEncryptionAuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CustomFieldsDbContext).Assembly);
        // In CustomFields, definition metadata (OptionSets, Groups, Definitions, Versions, Options, VisibilityRules)
        // created by the platform (TenantId == null) are inherited as shared templates across tenants,
        // while tenant-owned rows (TenantId != null) belong strictly to that tenant.
        modelBuilder
            .Entity<OptionSet>()
            .HasQueryFilter(s =>
                (CurrentTenantId == null && s.TenantId == null)
                || (
                    CurrentTenantId != null && (s.TenantId == CurrentTenantId || s.TenantId == null)
                )
            );

        modelBuilder
            .Entity<OptionSetVersion>()
            .HasQueryFilter(v =>
                (CurrentTenantId == null && v.TenantId == null)
                || (
                    CurrentTenantId != null && (v.TenantId == CurrentTenantId || v.TenantId == null)
                )
            );

        modelBuilder
            .Entity<OptionSetItem>()
            .HasQueryFilter(i =>
                (CurrentTenantId == null && i.TenantId == null)
                || (
                    CurrentTenantId != null && (i.TenantId == CurrentTenantId || i.TenantId == null)
                )
            );

        modelBuilder
            .Entity<FieldGroup>()
            .HasQueryFilter(g =>
                (CurrentTenantId == null && g.TenantId == null)
                || (
                    CurrentTenantId != null && (g.TenantId == CurrentTenantId || g.TenantId == null)
                )
            );

        modelBuilder
            .Entity<FieldDefinition>()
            .HasQueryFilter(d =>
                (CurrentTenantId == null && d.TenantId == null)
                || (
                    CurrentTenantId != null && (d.TenantId == CurrentTenantId || d.TenantId == null)
                )
            );

        modelBuilder
            .Entity<FieldVersion>()
            .HasQueryFilter(v =>
                (CurrentTenantId == null && v.TenantId == null)
                || (
                    CurrentTenantId != null && (v.TenantId == CurrentTenantId || v.TenantId == null)
                )
            );

        modelBuilder
            .Entity<FieldOption>()
            .HasQueryFilter(o =>
                (CurrentTenantId == null && o.TenantId == null)
                || (
                    CurrentTenantId != null && (o.TenantId == CurrentTenantId || o.TenantId == null)
                )
            );

        modelBuilder
            .Entity<FieldVisibilityRule>()
            .HasQueryFilter(r =>
                (CurrentTenantId == null && r.TenantId == null)
                || (
                    CurrentTenantId != null && (r.TenantId == CurrentTenantId || r.TenantId == null)
                )
            );

        // Tenant isolation: apply the global TenantId query filter to all tenant-aware
        // entities. CustomField has IsGloballyAvailable, so BaseDbContext automatically applies:
        // - Platform scope (CurrentTenantId == null): TenantId == null
        // - Tenant scope (CurrentTenantId != null): TenantId == CurrentTenantId || (TenantId == null && IsGloballyAvailable == true)
        ApplyTenantFilters(modelBuilder);

        // Database-layer scope invariant: a tenant-owned definition can never be globally
        // available. Platform-owned rows keep both meanings (null + true = Global,
        // null + false = PlatformOnly). Provider-aware because physical identifiers and
        // boolean literals differ per engine.
        ConfigureTenantScopeCheckConstraint(modelBuilder);

        // Optimistic concurrency tokens for encryption keys and migration sessions:
        // On SQL Server, native rowversion is database-managed.
        // On PostgreSQL and Oracle, byte[] row_version has no database generator,
        // so it must be application-managed to prevent null constraint violations.
        if (Provider != DatabaseProvider.SqlServer)
        {
            modelBuilder
                .Entity<CustomFieldMigrationSession>()
                .Property(e => e.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();

            modelBuilder
                .Entity<CustomFieldTenantEncryptionKey>()
                .Property(e => e.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
        }
    }

    /// <summary>
    /// Adds the tenant-scope check constraint to <see cref="CustomField"/> using the
    /// physical identifiers and boolean literal of the actual EF provider. Runs after
    /// <see cref="DatabaseConventions.ApplyConventions"/> has applied each provider's
    /// table/column naming, so the literal SQL targets conventioned names exactly.
    /// </summary>
    private void ConfigureTenantScopeCheckConstraint(ModelBuilder modelBuilder)
    {
        var (constraintName, constraintSql) = Provider switch
        {
            DatabaseProvider.SqlServer => (
                "CK_CustomFields_TenantScope",
                "[TenantId] IS NULL OR [IsGloballyAvailable] = 0"
            ),
            DatabaseProvider.PostgreSql => (
                "CK_custom_fields_tenant_scope",
                "\"tenant_id\" IS NULL OR \"is_globally_available\" = FALSE"
            ),
            DatabaseProvider.Oracle => (
                "CK_CUSTOM_FIELDS_TENANT_SCOPE",
                "\"TENANT_ID\" IS NULL OR \"IS_GLOBALLY_AVAILABLE\" = 0"
            ),
            _ => throw new InvalidOperationException(
                $"Unsupported database provider '{Provider}' for the CustomFields tenant-scope check constraint."
            ),
        };

        modelBuilder
            .Entity<CustomField>()
            .ToTable(table => table.HasCheckConstraint(constraintName, constraintSql));
    }

    /// <inheritdoc />
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        UpdateRowVersions();
        return base.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public override int SaveChanges()
    {
        UpdateRowVersions();
        return base.SaveChanges();
    }

    /// <summary>
    /// Generates fresh optimistic concurrency tokens for non-SQL Server providers on add/modify.
    /// </summary>
    private void UpdateRowVersions()
    {
        if (Provider == DatabaseProvider.SqlServer)
        {
            return;
        }

        var entries = ChangeTracker
            .Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified);

        foreach (var entry in entries)
        {
            if (entry.Entity is CustomFieldMigrationSession session)
            {
                session.RowVersion = Guid.NewGuid().ToByteArray();
            }
            else if (entry.Entity is CustomFieldTenantEncryptionKey key)
            {
                key.RowVersion = Guid.NewGuid().ToByteArray();
            }
        }
    }
}
