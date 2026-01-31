using System.Text.Json;
using Core.Application.Abstractions;
using Core.Domain.Primitives;
using Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Core.Infrastructure.Persistence;

/// <summary>
/// EF Core interceptor that automatically sets audit fields on save.
/// Also handles automatic writing to AuditLogs via IAuditService.
/// </summary>
public sealed class AuditableEntityInterceptor : SaveChangesInterceptor
{
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _dateTime;
    private readonly IAuditService _auditService;

    public AuditableEntityInterceptor(
        ICurrentUser currentUser,
        IDateTimeProvider dateTime,
        IAuditService auditService)
    {
        _currentUser = currentUser;
        _dateTime = dateTime;
        _auditService = auditService;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            await UpdateAuditableEntitiesAsync(eventData.Context, cancellationToken);
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
        {
            UpdateAuditableEntitiesAsync(eventData.Context).GetAwaiter().GetResult();
        }

        return base.SavingChanges(eventData, result);
    }

    private async Task UpdateAuditableEntitiesAsync(DbContext context, CancellationToken ct = default)
    {
        var entries = context.ChangeTracker.Entries<IAuditable>().ToList();
        var userId = _currentUser.UserIdOrDefault;
        var now = _dateTime.UtcNow;

        foreach (var entry in entries)
        {
            // Skip AuditLog entities to prevent recursion
            if (entry.Entity is AuditLog) continue;

            string eventType = "";
            string? oldValues = null;
            string? newValues = null;
            string? changedProps = null;

            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.SetCreated(userId);
                    eventType = AuditEventTypes.Create;
                    newValues = SerializeValues(entry.CurrentValues.Properties.ToDictionary(p => p.Name, p => entry.CurrentValues[p]));
                    break;

                case EntityState.Modified:
                    entry.Entity.SetModified(userId);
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
                            oldDict[prop.Name] = original;
                            newDict[prop.Name] = current;
                            changedList.Add(prop.Name);
                        }
                    }

                    if (changedList.Any())
                    {
                        oldValues = SerializeValues(oldDict);
                        newValues = SerializeValues(newDict);
                        changedProps = string.Join(", ", changedList);
                    }
                    break;
                
                // Note: Deleted state handled below in soft delete section
            }

            if (!string.IsNullOrEmpty(eventType))
            {
               await _auditService.LogEntityChangeAsync(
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

        // Handle soft deletes
        var softDeleteEntries = context.ChangeTracker.Entries<ISoftDeletable>()
            .Where(e => e.State == EntityState.Deleted)
            .ToList();

        foreach (var entry in softDeleteEntries)
        {
            // Convert hard delete to soft delete
            entry.State = EntityState.Modified;
            entry.Entity.SoftDelete(userId);

            await _auditService.LogEntityChangeAsync(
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
        var idProp = props.FirstOrDefault(p => p.Name.Equals("Id", StringComparison.OrdinalIgnoreCase));
        return idProp?.GetValue(entity)?.ToString();
    }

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
