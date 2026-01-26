using Core.Domain.Primitives;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Core.Infrastructure.Database;

/// <summary>
/// Base DbContext with common functionality for all modules.
/// Handles: Soft delete, auditing, database conventions.
/// </summary>
public abstract class BaseDbContext : DbContext
{
    private readonly DatabaseOptions _databaseOptions;

    protected BaseDbContext(DbContextOptions options, DatabaseOptions databaseOptions) : base(options)
    {
        _databaseOptions = databaseOptions;
    }

    /// <summary>
    /// Get the current database provider
    /// </summary>
    protected DatabaseProvider Provider => _databaseOptions.GetProvider();

    /// <summary>
    /// Get the schema (if configured)
    /// </summary>
    protected string? Schema => _databaseOptions.Schema;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Apply entity configurations from this assembly
        ApplyConfigurations(modelBuilder);

        // Apply global query filters (soft delete)
        ApplyGlobalFilters(modelBuilder);

        // Apply database-specific conventions (handles Bool/Guid/DateTime)
        DatabaseConventions.ApplyConventions(modelBuilder, Provider, Schema);
    }

    /// <summary>
    /// Override in derived class to apply entity configurations
    /// </summary>
    protected virtual void ApplyConfigurations(ModelBuilder modelBuilder)
    {
        // Apply all IEntityTypeConfiguration from derived context's assembly
        modelBuilder.ApplyConfigurationsFromAssembly(GetType().Assembly);
    }

    /// <summary>
    /// Apply soft delete filter to all entities
    /// </summary>
    private static void ApplyGlobalFilters(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            // Check if entity has IsDeleted property
            var isDeletedProperty = entityType.FindProperty("IsDeleted");
            if (isDeletedProperty != null && isDeletedProperty.ClrType == typeof(bool))
            {
                var parameter = System.Linq.Expressions.Expression.Parameter(entityType.ClrType, "e");
                var property = System.Linq.Expressions.Expression.Property(parameter, "IsDeleted");
                var falseConstant = System.Linq.Expressions.Expression.Constant(false);
                var comparison = System.Linq.Expressions.Expression.Equal(property, falseConstant);
                var lambda = System.Linq.Expressions.Expression.Lambda(comparison, parameter);

                modelBuilder.Entity(entityType.ClrType).HasQueryFilter(lambda);
            }
        }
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
        var entries = ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted);

        foreach (var entry in entries)
        {
            if (entry.Entity is AuditableEntity<Guid> auditableEntity)
            {
                switch (entry.State)
                {
                    case EntityState.Added:
                        auditableEntity.CreatedAt = DateTime.UtcNow;
                        break;

                    case EntityState.Modified:
                        auditableEntity.ModifiedAt = DateTime.UtcNow;
                        break;

                    case EntityState.Deleted:
                        // Soft delete
                        entry.State = EntityState.Modified;
                        auditableEntity.IsDeleted = true;
                        auditableEntity.DeletedAt = DateTime.UtcNow;
                        break;
                }
            }
        }
    }
}
