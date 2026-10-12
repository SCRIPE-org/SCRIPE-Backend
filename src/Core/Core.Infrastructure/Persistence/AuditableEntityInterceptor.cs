using System.Text.Json;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Primitives;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Infrastructure.Persistence;

/// <summary>
/// EF Core interceptor that writes entity change events to the centralized AuditLogs table.
///
/// IMPORTANT ARCHITECTURE NOTES:
/// - Registered as SINGLETON — compatible with AddDbContextPool (which resolves from root provider).
/// - Resolves IAuditService (scoped) lazily per invocation via IServiceScopeFactory.
/// - This interceptor is auto-wired to ALL module DbContexts via DatabaseExtensions.
/// - It ONLY writes to AuditLogs (via IAuditService). It does NOT set entity timestamps.
/// - Entity timestamps (CreatedAt, ModifiedAt, etc.) are handled by BaseDbContext.HandleAuditableEntities().
/// - AuditLogs are always written to Identity's DB (IAuditDbContext → IdentityDbContext).
/// - If IAuditDbContext is not registered (e.g., microservice without Identity), audit writes are silently skipped.
/// </summary>
public sealed class AuditableEntityInterceptor : SaveChangesInterceptor
{
    private readonly IServiceScopeFactory _scopeFactory;

    public AuditableEntityInterceptor(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        if (eventData.Context is not null)
        {
            await WriteAuditLogsAsync(eventData.Context, cancellationToken);
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result
    )
    {
        if (eventData.Context is not null)
        {
            WriteAuditLogsAsync(eventData.Context).GetAwaiter().GetResult();
        }

        return base.SavingChanges(eventData, result);
    }

    /// <summary>
    /// Capture entity changes from the ChangeTracker and write AuditLog entries.
    /// Creates a DI scope per invocation to resolve scoped IAuditService.
    /// This does NOT modify entity timestamps — that's BaseDbContext's responsibility.
    /// </summary>
    private async Task WriteAuditLogsAsync(DbContext context, CancellationToken ct = default)
    {
        // Create a scope to resolve scoped services (IAuditService depends on scoped IAuditDbContext)
        using var scope = _scopeFactory.CreateScope();
        var auditService = scope.ServiceProvider.GetService<IAuditService>();
        if (auditService is null)
            return; // IAuditService not registered (microservice mode)
        var entries = context.ChangeTracker.Entries<IAuditable>().ToList();

        foreach (var entry in entries)
        {
            // Skip AuditLog entities to prevent infinite recursion
            if (entry.Entity is AuditLog)
                continue;

            string eventType = "";
            string? oldValues = null;
            string? newValues = null;
            string? changedProps = null;

            switch (entry.State)
            {
                case EntityState.Added:
                    eventType = AuditEventTypes.Create;
                    newValues = SerializeValues(
                        entry.CurrentValues.Properties.ToDictionary(
                            p => p.Name,
                            p => GetAuditSafeValue(p, entry.CurrentValues[p])
                        )
                    );
                    break;

                case EntityState.Modified:
                    eventType = AuditEventTypes.Update;

                    var properties = entry.OriginalValues.Properties;
                    var oldDict = new Dictionary<string, object?>();
                    var newDict = new Dictionary<string, object?>();
                    var changedList = new List<string>();

                    foreach (var prop in properties)
                    {
                        var original = entry.OriginalValues[prop];
                        var current = entry.CurrentValues[prop];

                        if (!Equals(original, current))
                        {
                            oldDict[prop.Name] = GetAuditSafeValue(prop, original);
                            newDict[prop.Name] = GetAuditSafeValue(prop, current);
                            changedList.Add(prop.Name);
                        }
                    }

                    if (changedList.Any())
                    {
                        oldValues = SerializeValues(oldDict);
                        newValues = SerializeValues(newDict);
                        changedProps = string.Join(", ", changedList);
                    }
                    else
                    {
                        // No actual changes detected — skip audit log
                        continue;
                    }
                    break;

                case EntityState.Deleted:
                    // Note: Soft deletes are converted to Modified state by BaseDbContext.
                    // This handles hard deletes only (rare, but captured).
                    eventType = AuditEventTypes.Delete;
                    oldValues = SerializeValues(
                        entry.OriginalValues.Properties.ToDictionary(
                            p => p.Name,
                            p => GetAuditSafeValue(p, entry.OriginalValues[p])
                        )
                    );
                    break;

                default:
                    continue;
            }

            if (!string.IsNullOrEmpty(eventType))
            {
                await auditService.LogEntityChangeAsync(
                    eventType,
                    entry.Entity.GetType().Name,
                    GetEntityId(entry.Entity),
                    oldValues,
                    newValues,
                    changedProps,
                    ct
                );
            }
        }

        // Handle soft deletes — these are entities that BaseDbContext converts from
        // EntityState.Deleted to EntityState.Modified with IsDeleted = true.
        // We need to capture them BEFORE BaseDbContext processes them (interceptor runs first).
        var softDeleteEntries = context
            .ChangeTracker.Entries<ISoftDeletable>()
            .Where(e => e.State == EntityState.Deleted)
            .ToList();

        foreach (var entry in softDeleteEntries)
        {
            await auditService.LogEntityChangeAsync(
                AuditEventTypes.Delete,
                entry.Entity.GetType().Name,
                GetEntityId(entry.Entity),
                "Soft Deleted",
                null,
                "IsDeleted",
                ct
            );
        }
    }

    private string? GetEntityId(object entity)
    {
        var props = entity.GetType().GetProperties();
        var idProp = props.FirstOrDefault(p =>
            p.Name.Equals("Id", StringComparison.OrdinalIgnoreCase)
        );
        return idProp?.GetValue(entity)?.ToString();
    }

    private static object? GetAuditSafeValue(Microsoft.EntityFrameworkCore.Metadata.IProperty property, object? value) =>
        property.PropertyInfo?.IsDefined(typeof(AuditRedactedAttribute), inherit: true) == true
            ? "[REDACTED]"
            : value;

    private string SerializeValues(object values)
    {
        try
        {
            return JsonSerializer.Serialize(values);
        }
        catch
        {
            return "{}";
        }
    }
}
