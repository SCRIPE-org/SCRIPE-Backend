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
public abstract partial class SoftDeleteCleanupJob<TContext> : RecurringJobBase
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
    protected virtual List<Type>? GetCustomCleanupOrder() => null;

    protected override async Task ExecuteJobAsync(CancellationToken ct)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-Options.RetentionDays);
        LogCleanupStarting(Logger, JobId, cutoffDate, Options.RetentionDays);

        // Run module-specific pre-cleanup logic
        await PreCleanupAsync(cutoffDate, ct);

        // Get ordered list of entity types to clean up
        var entityTypes = GetCustomCleanupOrder() ?? BuildFkSafeOrder();

        var totalDeleted = 0;

        foreach (var entityType in entityTypes)
        {
            try
            {
                var gdprAttr =
                    System.Reflection.CustomAttributeExtensions.GetCustomAttribute<Core.Domain.Abstractions.GdprRetentionAttribute>(
                        entityType
                    );
                var entityCutoffDate = gdprAttr is { Days: > 0 }
                    ? DateTime.UtcNow.AddDays(-gdprAttr.Days)
                    : cutoffDate;

                var deleted = await DeleteSoftDeletedEntitiesAsync(
                    entityType,
                    entityCutoffDate,
                    ct
                );
                if (deleted > 0)
                {
                    LogEntityDeleted(Logger, JobId, deleted, entityType.Name);
                    totalDeleted += deleted;
                }
            }
            catch (Exception ex)
            {
                // Log but continue with other entity types
                LogEntityCleanupFailed(Logger, ex, JobId, entityType.Name, ex.Message);
            }
        }

        // Run module-specific post-cleanup logic
        await PostCleanupAsync(totalDeleted, ct);

        LogCleanupComplete(Logger, JobId, totalDeleted);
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
    /// Allows module-specific cleanup jobs to apply additional SQL-translatable exclusions
    /// before soft-deleted rows are permanently purged.
    /// </summary>
    protected virtual Task<IQueryable<TEntity>> ApplyPurgeExclusionsAsync<TEntity>(
        IQueryable<TEntity> query,
        CancellationToken ct
    )
        where TEntity : class, ISoftDeletable => Task.FromResult(query);

    /// <summary>
    /// Strongly-typed deletion method invoked via reflection.
    /// IgnoreQueryFilters: this job runs in a background DI scope with no HttpContext, so
    /// ICurrentUser.TenantId (and therefore BaseDbContext's tenant global filter) always
    /// resolves to null. Without bypassing the filter, this would only ever delete rows
    /// where TenantId IS NULL, silently skipping every real tenant's soft-deleted records.
    /// Retention cleanup is a system-level sweep across all tenants by design.
    /// </summary>
    private async Task<int> DeleteTypedAsync<TEntity>(DateTime cutoffDate, CancellationToken ct)
        where TEntity : class, ISoftDeletable
    {
        var query = Context
            .Set<TEntity>()
            .IgnoreQueryFilters()
            .Where(e => e.IsDeleted && e.DeletedAt < cutoffDate);

        query = await ApplyPurgeExclusionsAsync(query, ct);

        return await query
            .OrderBy(e => e.DeletedAt)
            .Take(Options.BatchSize)
            .ExecuteDeleteAsync(ct);
    }

    /// <summary>
    /// Auto-discover ISoftDeletable entity types from the DbContext model
    /// and sort them in FK-safe deletion order (children/dependents first, principals last).
    /// Uses topological sort based on EF Core's navigation metadata.
    /// </summary>
    private List<Type> BuildFkSafeOrder()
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
                    // et depends on principal → et MUST be deleted BEFORE principal can be deleted
                    dependencies[principal].Add(et);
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
                LogCircularFk(Logger, JobId, et.ClrType.Name);
                sorted.Add(et.ClrType);
            }
        }

        return sorted;
    }

    #region LoggerMessages

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "[{JobId}] Cleaning up soft-deleted records before {CutoffDate} (retention: {Days} days)"
    )]
    private static partial void LogCleanupStarting(
        ILogger logger,
        string jobId,
        DateTime cutoffDate,
        int days
    );

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "[{JobId}] Deleted {Count} {EntityType} records"
    )]
    private static partial void LogEntityDeleted(
        ILogger logger,
        string jobId,
        int count,
        string entityType
    );

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "[{JobId}] Failed to clean up {EntityType}: {Message}"
    )]
    private static partial void LogEntityCleanupFailed(
        ILogger logger,
        Exception ex,
        string jobId,
        string entityType,
        string message
    );

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "[{JobId}] Cleanup complete. Total records permanently deleted: {Total}"
    )]
    private static partial void LogCleanupComplete(ILogger logger, string jobId, int total);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "[{JobId}] Circular FK dependency detected for {Entity} — adding at end"
    )]
    private static partial void LogCircularFk(ILogger logger, string jobId, string entity);

    #endregion
}
