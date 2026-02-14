using System.Text.Json;
using Core.Application.Events;
using Core.Domain.Events;
using Core.Domain.Primitives;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using IHasDomainEvents = Core.Domain.Primitives.IHasDomainEvents;

namespace Core.Infrastructure.Outbox;

/// <summary>
/// EF Core SaveChanges interceptor that captures domain events from aggregate roots
/// and persists them as <see cref="OutboxMessage"/> rows in the SAME transaction.
/// <para>
/// This guarantees atomicity: if the business data is saved, the events are saved too.
/// If the transaction rolls back, both are rolled back. No orphaned events.
/// </para>
/// </summary>
public class OutboxInterceptor : SaveChangesInterceptor
{
    private readonly ILogger<OutboxInterceptor> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    public OutboxInterceptor(ILogger<OutboxInterceptor> logger)
    {
        _logger = logger;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        if (eventData.Context is null)
            return await base.SavingChangesAsync(eventData, result, cancellationToken);

        var context = eventData.Context;

        // Collect domain events from all aggregate roots
        var aggregatesWithEvents = context
            .ChangeTracker.Entries<IHasDomainEvents>()
            .Where(e => e.Entity.DomainEvents.Count > 0)
            .Select(e => e.Entity)
            .ToList();

        if (aggregatesWithEvents.Count == 0)
            return await base.SavingChangesAsync(eventData, result, cancellationToken);

        var outboxMessages = new List<OutboxMessage>();

        foreach (var aggregate in aggregatesWithEvents)
        {
            foreach (var domainEvent in aggregate.DomainEvents)
            {
                var outboxMessage = new OutboxMessage
                {
                    Id = domainEvent.EventId,
                    Type =
                        domainEvent.GetType().AssemblyQualifiedName
                        ?? domainEvent.GetType().FullName!,
                    Content = JsonSerializer.Serialize(
                        domainEvent,
                        domainEvent.GetType(),
                        JsonOptions
                    ),
                    OccurredOn = domainEvent.OccurredOn,
                    ProcessedOn = null,
                    RetryCount = 0,
                    Error = null,
                };

                outboxMessages.Add(outboxMessage);
            }

            // Clear domain events so they aren't published again
            aggregate.ClearDomainEvents();
        }

        if (outboxMessages.Count > 0)
        {
            // Add outbox messages to the same DbContext (same transaction)
            await context.Set<OutboxMessage>().AddRangeAsync(outboxMessages, cancellationToken);

            _logger.LogDebug(
                "Captured {Count} domain event(s) into outbox from {AggregateCount} aggregate(s)",
                outboxMessages.Count,
                aggregatesWithEvents.Count
            );
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
