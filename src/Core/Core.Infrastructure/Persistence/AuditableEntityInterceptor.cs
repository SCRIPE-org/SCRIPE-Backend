using System.Runtime.CompilerServices;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Primitives;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Persistence;

/// <summary>
/// Captures entity changes before persistence and writes their audit records only after the owning
/// context has committed successfully. Failed saves retain one replaceable snapshot per tracked
/// entity, so a retry records the latest attempted state once and never audits a failed mutation.
/// </summary>
public sealed class AuditableEntityInterceptor : SaveChangesInterceptor
{
    private static readonly JsonSerializerOptions AuditJsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ConditionalWeakTable<DbContext, PendingAuditBatch> _pendingByContext = new();

    public AuditableEntityInterceptor(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
            CapturePendingChanges(eventData.Context);

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
            CapturePendingChanges(eventData.Context);

        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null && eventData.Context.Database.CurrentTransaction is null)
            await WriteCommittedAuditLogsAsync(eventData.Context, cancellationToken);

        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        if (eventData.Context is not null && eventData.Context.Database.CurrentTransaction is null)
            WriteCommittedAuditLogsAsync(eventData.Context).GetAwaiter().GetResult();

        return base.SavedChanges(eventData, result);
    }

    internal Task FlushCommittedChangesAsync(DbContext context, CancellationToken cancellationToken = default) =>
        WriteCommittedAuditLogsAsync(context, cancellationToken);

    internal void DiscardPendingChanges(DbContext context) => _pendingByContext.Remove(context);

    private void CapturePendingChanges(DbContext context)
    {
        var changes = context.ChangeTracker
            .Entries<IAuditable>()
            .Where(entry => entry.Entity is not AuditLog &&
                            entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();
        var activeEntities = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var batch = _pendingByContext.GetValue(context, static _ => new PendingAuditBatch());

        lock (batch)
        {
            foreach (var entry in changes)
            {
                activeEntities.Add(entry.Entity);
                var auditChange = CreateAuditChange(entry);
                if (auditChange is not null)
                    batch.Changes[entry.Entity] = auditChange;
                else
                    batch.Changes.Remove(entry.Entity);
            }

            // A caller may detach or undo an entry after a failed attempt. Do not emit its stale
            // snapshot if a later retry no longer includes that entity in the database operation.
            foreach (var entity in batch.Changes.Keys.Where(entity => !activeEntities.Contains(entity)).ToArray())
                batch.Changes.Remove(entity);
        }
    }

    private async Task WriteCommittedAuditLogsAsync(DbContext context, CancellationToken cancellationToken = default)
    {
        if (!_pendingByContext.TryGetValue(context, out var batch))
            return;

        AuditChange[] committedChanges;
        lock (batch)
        {
            committedChanges = batch.Changes.Values.ToArray();
            batch.Changes.Clear();
        }

        if (committedChanges.Length == 0)
            return;

        using var scope = _scopeFactory.CreateScope();
        var auditService = scope.ServiceProvider.GetService<IAuditService>();
        if (auditService is null)
            return;

        var logger = scope.ServiceProvider.GetService<ILogger<AuditableEntityInterceptor>>();
        foreach (var change in committedChanges)
        {
            try
            {
                await auditService.LogEntityChangeAsync(
                    change.EventType,
                    change.EntityType,
                    change.EntityId,
                    change.OldValues,
                    change.NewValues,
                    change.ChangedProperties,
                    cancellationToken);
            }
            catch (Exception exception)
            {
                // The owning business transaction has already committed. Keep audit delivery
                // failures from turning a successful write into an apparent failed-save retry.
                logger?.LogError(
                    exception,
                    "Failed to write committed entity audit record for {EntityType} {EntityId}",
                    change.EntityType,
                    change.EntityId);
            }
        }
    }

    private static AuditChange? CreateAuditChange(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<IAuditable> entry)
    {
        var entity = entry.Entity;
        var entityType = entity.GetType().Name;
        var entityId = GetEntityId(entity);

        if (entry.State == EntityState.Added)
        {
            var newValues = entry.CurrentValues.Properties.ToDictionary(
                property => property.Name,
                property => GetAuditSafeValue(property, entry.CurrentValues[property]));
            return new AuditChange(AuditEventTypes.Create, entityType, entityId, null, SerializeValues(newValues), null);
        }

        if (entry.State == EntityState.Deleted)
        {
            var oldValues = entry.OriginalValues.Properties.ToDictionary(
                property => property.Name,
                property => GetAuditSafeValue(property, entry.OriginalValues[property]));
            return new AuditChange(AuditEventTypes.Delete, entityType, entityId, SerializeValues(oldValues), null, null);
        }

        if (entry.State != EntityState.Modified)
            return null;

        if (entity is ISoftDeletable softDeletable && softDeletable.IsDeleted &&
            entry.OriginalValues.Properties.Any(property =>
                property.Name == nameof(ISoftDeletable.IsDeleted) &&
                Equals(entry.OriginalValues[property], false)))
        {
            return new AuditChange(AuditEventTypes.Delete, entityType, entityId, "Soft Deleted", null, nameof(ISoftDeletable.IsDeleted));
        }

        var oldValuesForUpdate = new Dictionary<string, object?>();
        var newValuesForUpdate = new Dictionary<string, object?>();
        var changedProperties = new List<string>();
        foreach (var property in entry.OriginalValues.Properties)
        {
            var original = entry.OriginalValues[property];
            var current = entry.CurrentValues[property];
            if (Equals(original, current))
                continue;

            oldValuesForUpdate[property.Name] = GetAuditSafeValue(property, original);
            newValuesForUpdate[property.Name] = GetAuditSafeValue(property, current);
            changedProperties.Add(property.Name);
        }

        return changedProperties.Count == 0
            ? null
            : new AuditChange(
                AuditEventTypes.Update,
                entityType,
                entityId,
                SerializeValues(oldValuesForUpdate),
                SerializeValues(newValuesForUpdate),
                string.Join(", ", changedProperties));
    }

    private static object? GetAuditSafeValue(Microsoft.EntityFrameworkCore.Metadata.IProperty property, object? value) =>
        property.PropertyInfo?.IsDefined(typeof(AuditRedactedAttribute), inherit: true) == true
            ? "[REDACTED]"
            : value;

    private static string SerializeValues(object values)
    {
        try
        {
            return JsonSerializer.Serialize(values, AuditJsonOptions);
        }
        catch
        {
            return "{}";
        }
    }

    private static string? GetEntityId(object entity)
    {
        var idProperty = entity.GetType().GetProperties()
            .FirstOrDefault(property => property.Name.Equals("Id", StringComparison.OrdinalIgnoreCase));
        return idProperty?.GetValue(entity)?.ToString();
    }

    private sealed class PendingAuditBatch
    {
        public Dictionary<object, AuditChange> Changes { get; } = new(ReferenceEqualityComparer.Instance);
    }

    private sealed record AuditChange(
        string EventType,
        string EntityType,
        string? EntityId,
        string? OldValues,
        string? NewValues,
        string? ChangedProperties);
}
