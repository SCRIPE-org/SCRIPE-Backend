using Core.Domain.Primitives;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Core.Infrastructure.Database;

/// <summary>
/// Base DbContext with common functionality for all modules.
/// Handles: Auditing, database conventions.
/// NOTE: Global query filters for soft delete are removed due to Oracle provider issues.
/// Soft delete must be handled at the repository level.
/// </summary>
public abstract class BaseDbContext : DbContext
{
    private readonly DatabaseOptions _databaseOptions;

    protected BaseDbContext(DbContextOptions options, DatabaseOptions databaseOptions)
        : base(options)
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

        // Apply database-specific conventions (handles Guid/DateTime/String naming)
        DatabaseConventions.ApplyConventions(modelBuilder, Provider, Schema);

        // NOTE: Global query filters for IsDeleted are intentionally NOT applied here.
        // The Oracle EF Core provider has issues with boolean handling in query filters.
        // Soft delete filtering must be done at the repository level.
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
