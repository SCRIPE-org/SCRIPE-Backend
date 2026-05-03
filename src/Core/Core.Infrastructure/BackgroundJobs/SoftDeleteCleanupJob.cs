using Core.Domain.Primitives;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Shared configuration for soft-delete cleanup jobs.
/// Each module reads from "BackgroundJobs:SoftDeleteCleanup" (or overrides via its own section).
/// </summary>
public class SoftDeleteCleanupOptions
{
    public const string SectionName = "BackgroundJobs:SoftDeleteCleanup";

    /// <summary>
    /// Number of days after soft delete before permanent removal.
    /// Default: 30 days.
    /// </summary>
    public int RetentionDays { get; set; } = 30;

    /// <summary>
    /// Maximum records to delete per entity type per batch to avoid long transactions.
    /// Default: 1000.
    /// </summary>
    public int BatchSize { get; set; } = 1000;

    /// <summary>
    /// CRON expression for scheduling. Default: 3:00 AM daily.
    /// </summary>
    public string CronExpression { get; set; } = "0 3 * * *";

    /// <summary>
    /// Whether to enable this job. Default: true.
    /// </summary>
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// Generic base class for soft-delete cleanup jobs.
///
/// Auto-discovers all ISoftDeletable entities from the DbContext's EF model,
/// topologically sorts them by FK dependencies (children first, parents last),
/// and batch-deletes records past the retention period.
///
/// Override hooks:
///   - PreCleanupAsync:       Run custom logic before deletion (e.g., unlock guardian flags)
///   - PostCleanupAsync:      Run custom logic after deletion (e.g., logging, metrics)
///   - GetCustomCleanupOrder: Override the auto-discovered FK order with explicit entity ordering
/// </summary>
public abstract class SoftDeleteCleanupJob<TContext> : RecurringJobBase
    where TContext : DbContext
{
    protected TContext Context { get; }
    protected SoftDeleteCleanupOptions Options { get; }

    protected SoftDeleteCleanupJob(
        TContext context,
        IOptions<SoftDeleteCleanupOptions> options,
        ILogger logger
    )
        : base(logger)
    {
        Context = context;
        Options = options.Value;
    }

    public override string CronExpression => Options.CronExpression;

    /// <summary>
    /// Override to run custom logic BEFORE the cleanup starts.
    /// Example: Unlock guardian flags on soft-deleted entities (Identity module).
    /// </summary>
    protected virtual Task PreCleanupAsync(DateTime cutoffDate, CancellationToken ct) =>
        Task.CompletedTask;

    /// <summary>
    /// Override to run custom logic AFTER the cleanup completes.
    /// Example: Send metrics, audit the cleanup itself.
    /// </summary>
    protected virtual Task PostCleanupAsync(int totalDeleted, CancellationToken ct) =>
        Task.CompletedTask;

    /// <summary>
    /// Override to provide a custom FK-safe deletion order.
    /// Return entity CLR types in the order they should be deleted (children first, parents last).
    /// Return null to use automatic FK-based topological sort.
    /// </summary>
    protected virtual IReadOnlyList<Type>? GetCustomCleanupOrder() => null;

    protected override async Task ExecuteJobAsync(CancellationToken ct)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-Options.RetentionDays);
        Logger.LogInformation(
            "[{JobId}] Cleaning up soft-deleted records before {CutoffDate} (retention: {Days} days)",
            JobId,
            cutoffDate,
            Options.RetentionDays
        );

        // Run module-specific pre-cleanup logic
        await PreCleanupAsync(cutoffDate, ct);

        // Get ordered list of entity types to clean up
        var entityTypes = GetCustomCleanupOrder() ?? BuildFkSafeOrder();

        var totalDeleted = 0;

        foreach (var entityType in entityTypes)
        {
            try
            {
                var deleted = await DeleteSoftDeletedEntitiesAsync(entityType, cutoffDate, ct);
                if (deleted > 0)
                {
                    Logger.LogInformation(
                        "[{JobId}] Deleted {Count} {EntityType} records",
                        JobId,
                        deleted,
                        entityType.Name
                    );
                    totalDeleted += deleted;
                }
            }
            catch (Exception ex)
            {
                // Log but continue with other entity types
                Logger.LogWarning(
                    ex,
                    "[{JobId}] Failed to clean up {EntityType}: {Message}",
                    JobId,
                    entityType.Name,
                    ex.Message
                );
            }
        }

        // Run module-specific post-cleanup logic
        await PostCleanupAsync(totalDeleted, ct);

        Logger.LogInformation(
            "[{JobId}] Cleanup complete. Total records permanently deleted: {Total}",
            JobId,
            totalDeleted
        );
    }

    /// <summary>
    /// Delete soft-deleted records of a given entity type past the cutoff date.
    /// Uses raw SQL via ExecuteDeleteAsync for efficient bulk deletion.
    /// </summary>
    private async Task<int> DeleteSoftDeletedEntitiesAsync(
        Type entityType,
        DateTime cutoffDate,
        CancellationToken ct
    )
    {
        // Use reflection to call the generic method
        var method = typeof(SoftDeleteCleanupJob<TContext>)
            .GetMethod(
                nameof(DeleteTypedAsync),
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance
            )!
            .MakeGenericMethod(entityType);

        var task = (Task<int>)method.Invoke(this, [cutoffDate, ct])!;
        return await task;
    }

    /// <summary>
    /// Strongly-typed deletion method invoked via reflection.
    /// </summary>
    private async Task<int> DeleteTypedAsync<TEntity>(DateTime cutoffDate, CancellationToken ct)
        where TEntity : class, ISoftDeletable
    {
        return await Context
            .Set<TEntity>()
            .Where(e => e.IsDeleted && e.DeletedAt < cutoffDate)
            .OrderBy(e => e.DeletedAt)
            .Take(Options.BatchSize)
            .ExecuteDeleteAsync(ct);
    }

    /// <summary>
    /// Auto-discover ISoftDeletable entity types from the DbContext model
    /// and sort them in FK-safe deletion order (children/dependents first, principals last).
    /// Uses topological sort based on EF Core's navigation metadata.
    /// </summary>
    private IReadOnlyList<Type> BuildFkSafeOrder()
    {
        var model = Context.Model;

        // Find all entity types that implement ISoftDeletable
        var softDeletableTypes = model
            .GetEntityTypes()
            .Where(et => typeof(ISoftDeletable).IsAssignableFrom(et.ClrType))
            .Where(et => !et.IsOwned()) // Skip owned types
            .ToList();

        // Build dependency graph: entityType → set of types it depends on (principals)
        var dependencies = new Dictionary<IEntityType, HashSet<IEntityType>>();
        foreach (var et in softDeletableTypes)
        {
            dependencies[et] = new HashSet<IEntityType>();
        }

        foreach (var et in softDeletableTypes)
        {
            foreach (var fk in et.GetForeignKeys())
            {
                var principal = fk.PrincipalEntityType;
                if (dependencies.ContainsKey(principal) && principal != et)
                {
                    // et depends on principal → et should be deleted BEFORE principal
                    dependencies[et].Add(principal);
                }
            }
        }

        // Topological sort (Kahn's algorithm) — dependents first
        var sorted = new List<Type>();
        var noDeps = new Queue<IEntityType>(
            dependencies.Where(kv => kv.Value.Count == 0).Select(kv => kv.Key)
        );

        while (noDeps.Count > 0)
        {
            var node = noDeps.Dequeue();
            sorted.Add(node.ClrType);

            foreach (var (et, deps) in dependencies)
            {
                if (deps.Remove(node) && deps.Count == 0)
                {
                    noDeps.Enqueue(et);
                }
            }
        }

        // Any remaining types have circular dependencies — add them at the end
        foreach (var (et, deps) in dependencies)
        {
            if (deps.Count > 0 && !sorted.Contains(et.ClrType))
            {
                Logger.LogWarning(
                    "[{JobId}] Circular FK dependency detected for {Entity} — adding at end",
                    JobId,
                    et.ClrType.Name
                );
                sorted.Add(et.ClrType);
            }
        }

        return sorted;
    }
}
