using System.Runtime.CompilerServices;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Events;
using Core.Domain.Primitives;
using Core.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Infrastructure.Persistence;

/// <summary>
/// Captures entity changes before persistence and appends audit events to the owning context's
/// transactional outbox. Failed save attempts retain their pending event identities for same-context
/// retries, while an outer transaction rollback detaches rows that the database rolled back.
/// </summary>
public sealed class AuditableEntityInterceptor : SaveChangesInterceptor
{
    private static readonly JsonSerializerOptions AuditJsonOptions = new(
        JsonSerializerDefaults.Web
    );
    private static readonly JsonSerializerOptions OutboxJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ConditionalWeakTable<DbContext, PendingAuditBatch> _pendingByContext = new();

    /// <summary>
    /// Creates an interceptor that captures the initiating actor for transactional audit events.
    /// </summary>
    /// <param name="scopeFactory">Factory for resolving scoped actor and request metadata.</param>
    public AuditableEntityInterceptor(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        if (eventData.Context is not null)
            CapturePendingChanges(eventData.Context);

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result
    )
    {
        if (eventData.Context is not null)
            CapturePendingChanges(eventData.Context);

        return base.SavingChanges(eventData, result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        if (SeedingScope.IsActive || BulkAuditScope.IsActive)
            return base.SavedChanges(eventData, result);

        if (eventData.Context is not null)
        {
            RecordSuccessfulSave(eventData.Context);
            if (eventData.Context.Database.CurrentTransaction is null)
                WriteCommittedAuditLogsAsync(eventData.Context).GetAwaiter().GetResult();
        }

        return base.SavedChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default
    )
    {
        if (SeedingScope.IsActive || BulkAuditScope.IsActive)
            return await base.SavedChangesAsync(eventData, result, cancellationToken);

        if (eventData.Context is not null)
        {
            RecordSuccessfulSave(eventData.Context);
            if (eventData.Context.Database.CurrentTransaction is null)
                await WriteCommittedAuditLogsAsync(eventData.Context, cancellationToken);
        }

        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        // Keep pending outbox rows attached. EF leaves failed changes tracked, and a retry in the same
        // context must reuse the event identity while refreshing its snapshot.
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(
        DbContextErrorEventData eventData,
        CancellationToken cancellationToken = default
    )
    {
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    internal Task FlushCommittedChangesAsync(
        DbContext context,
        CancellationToken cancellationToken = default
    )
    {
        if (!_pendingByContext.TryGetValue(context, out var batch))
            return Task.CompletedTask;

        lock (batch)
        {
            // Successful saves in the committed transaction are complete. A failed save attempt
            // may still have an Added outbox row tracked by EF; preserve its identity map so a
            // later same-context retry coalesces with that row instead of adding a duplicate.
            batch.Changes.Clear();
            if (batch.CurrentAttempt.Count == 0)
                _pendingByContext.Remove(context);
        }

        return Task.CompletedTask;
    }

    internal void DiscardPendingChanges(DbContext context) => DetachPendingMessages(context);

    private void CapturePendingChanges(DbContext context)
    {
        if (SeedingScope.IsActive || BulkAuditScope.IsActive)
            return;

        if (context.Model.FindEntityType(typeof(OutboxMessage)) is null)
            return;

        var changes = context
            .ChangeTracker.Entries<IAuditable>()
            .Where(entry =>
                entry.Entity is not AuditLog
                && entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
            )
            .ToList();
        var batch = _pendingByContext.GetValue(context, static _ => new PendingAuditBatch());
        var actor = CaptureActor();

        lock (batch)
        {
            var changedEntities = new HashSet<object>(
                changes.Select(entry => entry.Entity),
                ReferenceEqualityComparer.Instance
            );
            foreach (var pending in batch.CurrentAttempt.ToArray())
            {
                if (
                    changedEntities.Contains(pending.Key)
                    && context.Entry(pending.Value).State == EntityState.Added
                )
                    continue;

                DetachMessages(context, [pending.Value]);
                batch.CurrentAttempt.Remove(pending.Key);
            }

            foreach (var entry in changes)
            {
                var auditChange = CreateAuditChange(entry);
                if (auditChange is null)
                {
                    if (batch.CurrentAttempt.Remove(entry.Entity, out var obsoleteMessage))
                        DetachMessages(context, [obsoleteMessage]);
                    continue;
                }

                var auditLog = CreateAuditLog(auditChange, actor);
                if (batch.CurrentAttempt.TryGetValue(entry.Entity, out var pendingMessage))
                {
                    // A prior SaveChanges attempt failed before commit. Preserve its stable ID and
                    // replace the payload so the eventual commit records the latest tracked values.
                    auditLog.Id = pendingMessage.Id;
                    auditLog.Timestamp = pendingMessage.OccurredOn;
                    var retryEvent = new EntityChangeAuditCommittedEvent(
                        pendingMessage.Id,
                        pendingMessage.OccurredOn,
                        auditLog
                    );
                    pendingMessage.Content = JsonSerializer.Serialize(
                        retryEvent,
                        OutboxJsonOptions
                    );
                    continue;
                }

                var auditEvent = new EntityChangeAuditCommittedEvent(
                    auditLog.Id,
                    auditLog.Timestamp,
                    auditLog
                );
                var outboxMessage = new OutboxMessage
                {
                    Id = auditEvent.EventId,
                    Type = typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                        ?? typeof(EntityChangeAuditCommittedEvent).FullName!,
                    Content = JsonSerializer.Serialize(auditEvent, OutboxJsonOptions),
                    OccurredOn = auditEvent.OccurredOn,
                    RetryCount = 0,
                };

                context.Set<OutboxMessage>().Add(outboxMessage);
                batch.CurrentAttempt[entry.Entity] = outboxMessage;
            }
        }
    }

    private void RecordSuccessfulSave(DbContext context)
    {
        if (!_pendingByContext.TryGetValue(context, out var batch))
            return;

        lock (batch)
        {
            if (context.Database.CurrentTransaction is not null)
                batch.Changes.AddRange(batch.CurrentAttempt.Values);
            batch.CurrentAttempt.Clear();
        }
    }

    private Task WriteCommittedAuditLogsAsync(
        DbContext context,
        CancellationToken cancellationToken = default
    )
    {
        if (!_pendingByContext.TryGetValue(context, out var batch))
            return Task.CompletedTask;

        lock (batch)
        {
            batch.Changes.Clear();
            batch.CurrentAttempt.Clear();
        }
        _pendingByContext.Remove(context);
        return Task.CompletedTask;
    }

    private void DetachPendingMessages(DbContext context)
    {
        if (!_pendingByContext.TryGetValue(context, out var batch))
            return;

        lock (batch)
        {
            DetachMessages(context, batch.Changes);
            DetachMessages(context, batch.CurrentAttempt.Values);
            batch.Changes.Clear();
            batch.CurrentAttempt.Clear();
        }

        _pendingByContext.Remove(context);
    }

    private static void DetachMessages(DbContext context, IEnumerable<OutboxMessage> messages)
    {
        foreach (var message in messages)
        {
            var entry = context.Entry(message);
            if (entry.State is EntityState.Added or EntityState.Unchanged)
                entry.State = EntityState.Detached;
        }
    }

    private AuditActor CaptureActor()
    {
        using var scope = _scopeFactory.CreateScope();
        var currentUser = scope.ServiceProvider.GetService<ICurrentUser>();
        var httpContextInfo = scope.ServiceProvider.GetService<IHttpContextInfo>();
        return new AuditActor(
            currentUser?.Id,
            currentUser?.EffectiveTenantId,
            currentUser?.Username,
            currentUser?.IsOperationalUser ?? false,
            httpContextInfo?.IpAddress,
            httpContextInfo?.UserAgent,
            httpContextInfo?.CorrelationId
        );
    }

    private static AuditLog CreateAuditLog(AuditChange change, AuditActor actor) =>
        new()
        {
            Id = Guid.NewGuid(),
            EventType = change.EventType,
            EntityType = change.EntityType,
            EntityId = change.EntityId,
            OldValues = change.OldValues,
            NewValues = change.NewValues,
            ChangedProperties = change.ChangedProperties,
            UserId = actor.UserId,
            TenantId = actor.TenantId,
            Username = actor.Username,
            IsOperationalUser = actor.IsOperationalUser,
            IpAddress = actor.IpAddress,
            UserAgent = actor.UserAgent,
            CorrelationId = actor.CorrelationId,
            IsSuccess = true,
            Timestamp = DateTime.UtcNow,
        };

    private static AuditChange? CreateAuditChange(
        Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<IAuditable> entry
    )
    {
        var entity = entry.Entity;
        var entityType = entity.GetType().Name;
        var entityId = GetEntityId(entity);

        if (entry.State == EntityState.Added)
        {
            var newValues = entry.CurrentValues.Properties.ToDictionary(
                property => property.Name,
                property => GetAuditSafeValue(property, entry.CurrentValues[property])
            );
            return new AuditChange(
                AuditEventTypes.Create,
                entityType,
                entityId,
                null,
                SerializeValues(newValues),
                null
            );
        }

        if (entry.State == EntityState.Deleted)
        {
            var oldValues = entry.OriginalValues.Properties.ToDictionary(
                property => property.Name,
                property => GetAuditSafeValue(property, entry.OriginalValues[property])
            );
            return new AuditChange(
                AuditEventTypes.Delete,
                entityType,
                entityId,
                SerializeValues(oldValues),
                null,
                null
            );
        }

        if (entry.State != EntityState.Modified)
            return null;

        if (
            entity is ISoftDeletable softDeletable
            && softDeletable.IsDeleted
            && entry.OriginalValues.Properties.Any(property =>
                property.Name == nameof(ISoftDeletable.IsDeleted)
                && Equals(entry.OriginalValues[property], false)
            )
        )
        {
            return new AuditChange(
                AuditEventTypes.Delete,
                entityType,
                entityId,
                "Soft Deleted",
                null,
                nameof(ISoftDeletable.IsDeleted)
            );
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
                string.Join(", ", changedProperties)
            );
    }

    private static object? GetAuditSafeValue(
        Microsoft.EntityFrameworkCore.Metadata.IProperty property,
        object? value
    ) =>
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
        var idProperty = entity
            .GetType()
            .GetProperties()
            .FirstOrDefault(property =>
                property.Name.Equals("Id", StringComparison.OrdinalIgnoreCase)
            );
        return idProperty?.GetValue(entity)?.ToString();
    }

    private sealed class PendingAuditBatch
    {
        public List<OutboxMessage> Changes { get; } = [];
        public Dictionary<object, OutboxMessage> CurrentAttempt { get; } =
            new(ReferenceEqualityComparer.Instance);
    }

    private sealed record AuditActor(
        Guid? UserId,
        Guid? TenantId,
        string? Username,
        bool IsOperationalUser,
        string? IpAddress,
        string? UserAgent,
        string? CorrelationId
    );

    private sealed record AuditChange(
        string EventType,
        string EntityType,
        string? EntityId,
        string? OldValues,
        string? NewValues,
        string? ChangedProperties
    );
}
