using Core.Application.Abstractions;
using Core.Domain.Primitives;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Core.Infrastructure.Database;

/// <summary>
/// Base DbContext with common functionality for all modules.
/// Handles: Auditing (with user tracking), database conventions.
/// NOTE: Global query filters for soft delete are removed due to Oracle provider issues.
/// Soft delete must be handled at the repository level.
/// </summary>
public abstract class BaseDbContext : DbContext
{
    private readonly DatabaseOptions _databaseOptions;
    private readonly ICurrentUser? _currentUser;

    protected BaseDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options)
    {
        _databaseOptions = databaseOptions;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Get the current database provider.
    /// Detects from the actual EF Core provider to support per-module provider overrides.
    /// </summary>
    protected DatabaseProvider Provider => DetectProvider();

    /// <summary>
    /// Get the schema (if configured).
    /// Override in module DbContext if using per-module schema.
    /// </summary>
    protected virtual string? Schema => DetectSchema();

    /// <summary>
    /// Get current user ID for auditing
    /// </summary>
    protected Guid? CurrentUserId => _currentUser?.Id;

    /// <summary>
    /// Register model finalizing conventions.
    /// SQL Server cascade/SetNull fix runs AFTER all entity configurations.
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        if (Provider == DatabaseProvider.SqlServer)
        {
            configurationBuilder.Conventions.Add(_ => new SqlServerCascadeFixConvention());
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Apply entity configurations from this assembly
        ApplyConfigurations(modelBuilder);

        // Apply database-specific conventions (handles Guid/DateTime/String naming)
        // Uses DetectProvider() which reads the ACTUAL EF provider, not shared config
        DatabaseConventions.ApplyConventions(modelBuilder, Provider, Schema);

        // NOTE: Global query filters for IsDeleted are intentionally NOT applied here.
        // The Oracle EF Core provider has issues with boolean handling in query filters.
        // Soft delete filtering must be done at the repository level.

        // Apply tenant isolation filters (optional - call from derived context if needed)
        // This is safe for Oracle because it uses Guid comparison, not boolean.
    }

    /// <summary>
    /// Detect the actual database provider from EF Core's configured provider.
    /// This ensures per-module provider overrides (e.g. Orders on SqlServer, Identity on Oracle)
    /// get the correct conventions applied.
    /// </summary>
    private DatabaseProvider DetectProvider()
    {
        var providerName = Database.ProviderName;
        return providerName switch
        {
            not null when providerName.Contains("SqlServer", StringComparison.OrdinalIgnoreCase) =>
                DatabaseProvider.SqlServer,
            not null when providerName.Contains("Oracle", StringComparison.OrdinalIgnoreCase) =>
                DatabaseProvider.Oracle,
            not null when providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) =>
                DatabaseProvider.PostgreSql,
            not null when providerName.Contains("PostgreSQL", StringComparison.OrdinalIgnoreCase) =>
                DatabaseProvider.PostgreSql,
            _ => _databaseOptions.GetProvider(), // Fallback to config
        };
    }

    /// <summary>
    /// Detect the schema. Module DbContexts should override this property
    /// if they need a different schema than the shared one.
    /// </summary>
    private string? DetectSchema()
    {
        return _databaseOptions.Schema;
    }

    /// <summary>
    /// Get current user's tenant ID for filtering
    /// </summary>
    protected Guid? CurrentTenantId => _currentUser?.TenantId;

    /// <summary>
    /// Apply tenant isolation filters to all entities implementing ITenantAwareEntity.
    /// Call this from derived context's OnModelCreating if tenant isolation is required.
    /// Note: Entities with TenantId = null will be visible to all (system/global data).
    ///
    /// IMPORTANT: System admins must use X-Tenant-Context (drill-down) to access tenant data.
    /// Without drill-down, they see only TenantId=null (system-level) records.
    /// This follows industry standards (AWS Root, Azure PIM) — no blanket data bypass.
    /// </summary>
    protected void ApplyTenantFilters(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            // Handle entities that implement ITenantAwareEntity
            if (
                typeof(Core.Domain.Abstractions.ITenantAwareEntity).IsAssignableFrom(
                    entityType.ClrType
                )
            )
            {
                var method = typeof(BaseDbContext)
                    .GetMethod(
                        nameof(ApplyTenantFilterForEntity),
                        System.Reflection.BindingFlags.NonPublic
                            | System.Reflection.BindingFlags.Instance
                    )!
                    .MakeGenericMethod(entityType.ClrType);

                method.Invoke(this, new object[] { modelBuilder });
            }
        }
    }

    /// <summary>
    /// Apply tenant filter for a specific entity type.
    /// Uses expression that references DbContext properties for runtime evaluation.
    /// No bypass for any admin — must drill-down to access tenant data.
    /// </summary>
    private void ApplyTenantFilterForEntity<TEntity>(ModelBuilder modelBuilder)
        where TEntity : class, Core.Domain.Abstractions.ITenantAwareEntity
    {
        // This lambda references 'this.CurrentTenantId' which EF Core evaluates per-query.
        // System admins without drill-down context see only TenantId=null data.
        // With drill-down (X-Tenant-Context header), CurrentTenantId returns the context tenant.
        modelBuilder
            .Entity<TEntity>()
            .HasQueryFilter(e =>
                e.TenantId == null
                || // Global data visible to all
                e.TenantId == CurrentTenantId // Tenant-specific data (own or drilled-down)
            );
    }

    /// <summary>
    /// Override in derived class to apply entity configurations
    /// </summary>
    protected virtual void ApplyConfigurations(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(GetType().Assembly);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        HandleAuditableEntities();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        HandleAuditableEntities();
        return base.SaveChanges();
    }

    private void HandleAuditableEntities()
    {
        var entries = ChangeTracker
            .Entries()
            .Where(e =>
                e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
            );

        var userId = CurrentUserId;

        foreach (var entry in entries)
        {
            // Handle audit timestamps using IAuditable interface (works for ANY ID type)
            if (entry.Entity is IAuditable auditable)
            {
                switch (entry.State)
                {
                    case EntityState.Added:
                        auditable.CreatedAt = DateTime.UtcNow;
                        auditable.CreatedBy = userId;
                        break;

                    case EntityState.Modified:
                        auditable.ModifiedAt = DateTime.UtcNow;
                        auditable.ModifiedBy = userId;
                        break;
                }
            }

            // Handle soft delete using ISoftDeletable interface (works for ANY ID type)
            if (entry.State == EntityState.Deleted && entry.Entity is ISoftDeletable softDeletable)
            {
                entry.State = EntityState.Modified;
                softDeletable.IsDeleted = true;
                softDeletable.DeletedAt = DateTime.UtcNow;
                softDeletable.DeletedBy = userId;
            }
        }
    }
}
