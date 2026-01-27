using Core.Application.Abstractions;
using Core.Domain.Primitives;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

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
    /// Get the current database provider
    /// </summary>
    protected DatabaseProvider Provider => _databaseOptions.GetProvider();

    /// <summary>
    /// Get the schema (if configured)
    /// </summary>
    protected string? Schema => _databaseOptions.Schema;

    /// <summary>
    /// Get current user ID for auditing
    /// </summary>
    protected Guid? CurrentUserId => _currentUser?.Id;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Apply entity configurations from this assembly
        ApplyConfigurations(modelBuilder);

        // Apply database-specific conventions (handles Guid/DateTime/String naming)
        DatabaseConventions.ApplyConventions(modelBuilder, Provider, Schema);

        // NOTE: Global query filters for IsDeleted are intentionally NOT applied here.
        // The Oracle EF Core provider has issues with boolean handling in query filters.
        // Soft delete filtering must be done at the repository level.

        // Apply tenant isolation filters (optional - call from derived context if needed)
        // This is safe for Oracle because it uses Guid comparison, not boolean.
    }

    /// <summary>
    /// Get current user's tenant ID for filtering
    /// </summary>
    protected Guid? CurrentTenantId => _currentUser?.TenantId;

    /// <summary>
    /// Apply tenant isolation filters to all entities implementing ITenantAwareEntity.
    /// Call this from derived context's OnModelCreating if tenant isolation is required.
    /// Note: Entities with TenantId = null will be visible to all (system/global data).
    /// </summary>
    protected void ApplyTenantFilters(ModelBuilder modelBuilder)
    {
        // Only apply if we have a tenant context
        var tenantId = CurrentTenantId;

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (
                typeof(Core.Domain.Abstractions.ITenantAwareEntity).IsAssignableFrom(
                    entityType.ClrType
                )
            )
            {
                var parameter = System.Linq.Expressions.Expression.Parameter(
                    entityType.ClrType,
                    "e"
                );
                var tenantProperty = System.Linq.Expressions.Expression.Property(
                    parameter,
                    "TenantId"
                );

                // Filter: TenantId == currentTenantId OR TenantId == null (global data)
                var currentTenantConstant = System.Linq.Expressions.Expression.Constant(
                    tenantId,
                    typeof(Guid?)
                );
                var nullConstant = System.Linq.Expressions.Expression.Constant(null, typeof(Guid?));

                var matchesTenant = System.Linq.Expressions.Expression.Equal(
                    tenantProperty,
                    currentTenantConstant
                );
                var isGlobal = System.Linq.Expressions.Expression.Equal(
                    tenantProperty,
                    nullConstant
                );
                var filter = System.Linq.Expressions.Expression.OrElse(matchesTenant, isGlobal);

                var lambda = System.Linq.Expressions.Expression.Lambda(filter, parameter);
                entityType.SetQueryFilter(lambda);
            }
        }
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
