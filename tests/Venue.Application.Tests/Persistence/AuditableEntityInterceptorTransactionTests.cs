using System.Text.Json;
using Core.Application.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Events;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Venue.Domain.Entities;

namespace Venue.Application.Tests.Persistence;

/// <summary>
/// Verifies audit outbox rows follow individual save attempts and enclosing EF transactions.
/// </summary>
public sealed class AuditableEntityInterceptorTransactionTests
{
    private static readonly JsonSerializerOptions OutboxJsonOptions = new(
        JsonSerializerDefaults.Web
    );

    /// <summary>Preserves a prior committed snapshot while discarding a later failed save attempt.</summary>
    [Fact]
    public async Task Explicit_transaction_audits_successful_save_but_discards_later_failed_save()
    {
        await using var database = new ReservationRepositoryTestHarness();
        await using var services = new ServiceCollection().BuildServiceProvider();

        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);
        var failedSaveInterceptor = new FailNamedResourceOnceInterceptor("synthetic failed save");
        var tenantId = Guid.NewGuid();
        var committed = NewResource(tenantId, "synthetic committed save");
        var failed = NewResource(tenantId, "synthetic failed save");

        await using (
            var context = database.CreateContext(
                tenantId,
                auditInterceptor,
                transactionInterceptor,
                failedSaveInterceptor
            )
        )
        {
            await EnsureOutboxTableAsync(context);
            await using var transaction = await context.Database.BeginTransactionAsync();

            context.SchedulableResources.Add(committed);
            await context.SaveChangesAsync();

            context.SchedulableResources.Add(failed);
            await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync());

            await transaction.CommitAsync();
        }

        await using var verification = database.CreateContext(tenantId);
        Assert.True(
            await verification
                .SchedulableResources.AsNoTracking()
                .AnyAsync(row => row.Id == committed.Id)
        );
        Assert.False(
            await verification
                .SchedulableResources.AsNoTracking()
                .AnyAsync(row => row.Id == failed.Id)
        );
        var outbox = await verification
            .OutboxMessages.AsNoTracking()
            .Where(message =>
                message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
            )
            .ToListAsync();
        var auditEvent = Assert.Single(outbox);
        var payload = JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
            auditEvent.Content,
            OutboxJsonOptions
        );
        Assert.NotNull(payload);
        Assert.Equal(auditEvent.Id, payload.EventId);
        Assert.Equal(committed.Id.ToString(), payload.AuditLog.EntityId);
        Assert.Contains(committed.Name, payload.AuditLog.NewValues, StringComparison.Ordinal);
        Assert.DoesNotContain(failed.Name, payload.AuditLog.NewValues, StringComparison.Ordinal);
    }

    /// <summary>Reuses a failed save's pending audit identity when the same context retries after transaction commit.</summary>
    [Fact]
    public async Task Failed_save_retry_after_transaction_commit_persists_one_audit_event()
    {
        await using var database = new ReservationRepositoryTestHarness();
        await using var services = new ServiceCollection().BuildServiceProvider();

        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);
        var failedSaveInterceptor = new FailNamedResourceOnceInterceptor(
            "retry after transaction commit"
        );
        var tenantId = Guid.NewGuid();
        var committed = NewResource(tenantId, "committed before failure");
        var retried = NewResource(tenantId, "retry after transaction commit");
        var pendingEventId = Guid.Empty;

        await using (
            var context = database.CreateContext(
                tenantId,
                auditInterceptor,
                transactionInterceptor,
                failedSaveInterceptor
            )
        )
        {
            await EnsureOutboxTableAsync(context);
            await using (var transaction = await context.Database.BeginTransactionAsync())
            {
                context.SchedulableResources.Add(committed);
                await context.SaveChangesAsync();

                context.SchedulableResources.Add(retried);
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    context.SaveChangesAsync()
                );
                pendingEventId = context
                    .Set<OutboxMessage>()
                    .Local.Single(message =>
                        message.Content.Contains(retried.Id.ToString(), StringComparison.Ordinal)
                    )
                    .Id;

                await transaction.CommitAsync();
            }

            // The failed business write remains tracked and is now retried as a successful save.
            await context.SaveChangesAsync();
        }

        await using var verification = database.CreateContext(tenantId);
        Assert.True(
            await verification
                .SchedulableResources.AsNoTracking()
                .AnyAsync(row => row.Id == committed.Id)
        );
        Assert.True(
            await verification
                .SchedulableResources.AsNoTracking()
                .AnyAsync(row => row.Id == retried.Id)
        );
        var messages = await verification
            .OutboxMessages.AsNoTracking()
            .Where(message =>
                message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
            )
            .ToListAsync();
        Assert.Equal(2, messages.Count);

        var payloads = messages
            .Select(message =>
                JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                    message.Content,
                    OutboxJsonOptions
                )
            )
            .Where(payload => payload is not null)
            .Cast<EntityChangeAuditCommittedEvent>()
            .ToArray();
        Assert.Single(payloads, payload => payload.AuditLog.EntityId == committed.Id.ToString());
        var retryEvent = Assert.Single(
            payloads,
            payload => payload.AuditLog.EntityId == retried.Id.ToString()
        );
        Assert.Equal(pendingEventId, retryEvent.EventId);
    }

    /// <summary>Preserves one audit snapshot for each successful save of the same tracked entity.</summary>
    [Fact]
    public async Task Explicit_transaction_preserves_each_successful_save_for_the_same_entity()
    {
        await using var database = new ReservationRepositoryTestHarness();
        await using var services = new ServiceCollection().BuildServiceProvider();

        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);
        var tenantId = Guid.NewGuid();
        var resource = NewResource(tenantId, "first committed value");

        await using (
            var context = database.CreateContext(tenantId, auditInterceptor, transactionInterceptor)
        )
        {
            await EnsureOutboxTableAsync(context);
            await using var transaction = await context.Database.BeginTransactionAsync();

            context.SchedulableResources.Add(resource);
            await context.SaveChangesAsync();

            resource.Name = "second committed value";
            await context.SaveChangesAsync();

            await transaction.CommitAsync();
        }

        await using var verification = database.CreateContext(tenantId);
        var messages = await verification
            .OutboxMessages.AsNoTracking()
            .Where(message =>
                message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
            )
            .ToListAsync();
        Assert.Equal(2, messages.Count);

        var payloads = messages
            .Select(message =>
                JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                    message.Content,
                    OutboxJsonOptions
                )
            )
            .Where(message => message is not null)
            .Cast<EntityChangeAuditCommittedEvent>()
            .Select(message => message.AuditLog)
            .ToArray();

        var create = Assert.Single(payloads, log => log.EventType == AuditEventTypes.Create);
        Assert.Contains("first committed value", create.NewValues, StringComparison.Ordinal);

        var update = Assert.Single(payloads, log => log.EventType == AuditEventTypes.Update);
        Assert.Contains("first committed value", update.OldValues, StringComparison.Ordinal);
        Assert.Contains("second committed value", update.NewValues, StringComparison.Ordinal);
    }

    /// <summary>Removes business and audit outbox data when the explicit transaction rolls back.</summary>
    [Fact]
    public async Task Explicit_transaction_rollback_removes_the_business_write_and_audit_outbox_row()
    {
        await using var database = new ReservationRepositoryTestHarness();
        await using var services = new ServiceCollection().BuildServiceProvider();

        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);
        var tenantId = Guid.NewGuid();
        var resource = NewResource(tenantId, "rolled back resource");

        await using (
            var context = database.CreateContext(tenantId, auditInterceptor, transactionInterceptor)
        )
        {
            await EnsureOutboxTableAsync(context);
            await using var transaction = await context.Database.BeginTransactionAsync();
            context.SchedulableResources.Add(resource);
            await context.SaveChangesAsync();
            await transaction.RollbackAsync();
        }

        await using var verification = database.CreateContext(tenantId);
        Assert.False(
            await verification
                .SchedulableResources.AsNoTracking()
                .AnyAsync(row => row.Id == resource.Id)
        );
        Assert.Empty(
            await verification
                .OutboxMessages.AsNoTracking()
                .Where(message =>
                    message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                )
                .ToListAsync()
        );
    }

    /// <summary>Suppresses all outbox message creation when SeedingScope is active.</summary>
    [Fact]
    public async Task SeedingScope_suppresses_outbox_message_creation_during_saves()
    {
        await using var database = new ReservationRepositoryTestHarness();
        await using var services = new ServiceCollection().BuildServiceProvider();

        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);
        var tenantId = Guid.NewGuid();
        var resource = NewResource(tenantId, "seeded resource without outbox");

        using (SeedingScope.Begin())
        {
            Assert.True(SeedingScope.IsActive);

            await using var context = database.CreateContext(
                tenantId,
                auditInterceptor,
                transactionInterceptor
            );
            await EnsureOutboxTableAsync(context);

            context.SchedulableResources.Add(resource);
            await context.SaveChangesAsync();
        }

        Assert.False(SeedingScope.IsActive);

        await using var verification = database.CreateContext(tenantId);
        Assert.True(
            await verification
                .SchedulableResources.AsNoTracking()
                .AnyAsync(row => row.Id == resource.Id)
        );
        Assert.Empty(
            await verification
                .OutboxMessages.AsNoTracking()
                .Where(message =>
                    message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                )
                .ToListAsync()
        );
    }

    /// <summary>Ensures SeedingScope ambient state restores cleanly across nested scopes.</summary>
    [Fact]
    public void SeedingScope_ambient_state_restores_cleanly_across_nested_scopes()
    {
        Assert.False(SeedingScope.IsActive);

        using (SeedingScope.Begin())
        {
            Assert.True(SeedingScope.IsActive);

            using (SeedingScope.Begin())
            {
                Assert.True(SeedingScope.IsActive);
            }

            Assert.True(SeedingScope.IsActive);
        }

        Assert.False(SeedingScope.IsActive);
    }

    private static SchedulableResource NewResource(Guid tenantId, string name) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FacilityResourceProfileId = Guid.NewGuid(),
            Name = name,
        };

    private static Task<int> EnsureOutboxTableAsync(DbContext context) =>
        context.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS outbox_messages (
                id TEXT NOT NULL PRIMARY KEY,
                type TEXT NOT NULL,
                content TEXT NOT NULL,
                occurred_on TEXT NOT NULL,
                processed_on TEXT NULL,
                retry_count INTEGER NOT NULL DEFAULT 0,
                error TEXT NULL
            );
            """
        );

    private sealed class FailNamedResourceOnceInterceptor(string name) : SaveChangesInterceptor
    {
        private int _hasFailed;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            var shouldFail =
                eventData
                    .Context?.ChangeTracker.Entries<SchedulableResource>()
                    .Any(entry => entry.State == EntityState.Added && entry.Entity.Name == name)
                == true;

            if (shouldFail && Interlocked.Exchange(ref _hasFailed, 1) == 0)
                throw new InvalidOperationException("Synthetic persistence failure.");

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
