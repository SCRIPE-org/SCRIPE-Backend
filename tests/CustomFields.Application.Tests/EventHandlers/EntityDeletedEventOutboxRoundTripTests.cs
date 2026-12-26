using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Entities;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace CustomFields.Application.Tests.EventHandlers;

/// <summary>
/// End-to-end outbox dispatch tests verifying <see cref="OutboxProcessorJob"/> delivers serialized
/// <see cref="EntityDeletedEvent"/> payloads through <see cref="ScripeDomainEventPublisher"/> and
/// AstraFlow mediator into <see cref="CustomFields.Application.EventHandlers.EntityDeletedEventHandler"/>.
/// </summary>
public sealed class EntityDeletedEventOutboxRoundTripTests
{
    private static readonly JsonSerializerOptions OutboxJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private static ServiceProvider BuildServiceProvider(string databaseName)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(new DatabaseOptions());

        // Background outbox workers execute without an HTTP request tenant context.
        var backgroundUser = Substitute.For<ICurrentUser>();
        backgroundUser.TenantId.Returns((Guid?)null);
        services.AddScoped(_ => backgroundUser);

        services.AddDbContext<SqlServerCustomFieldsDbContext>(options =>
            options.UseInMemoryDatabase(databaseName)
        );
        services.AddScoped<CustomFieldsDbContext>(sp =>
            sp.GetRequiredService<SqlServerCustomFieldsDbContext>()
        );
        services.AddScoped<IEntityReferenceCleanupService, EntityReferenceCleanupService>();

        services.AddAstraFlowMediator(
            _ => { },
            [typeof(CustomFields.Application.DependencyInjection)]
        );
        services.AddScoped<IDomainEventPublisher, ScripeDomainEventPublisher>();

        services.AddSingleton(
            new OutboxContextRegistry([
                new OutboxContextRegistration(typeof(SqlServerCustomFieldsDbContext)),
            ])
        );

        var distributedLock = Substitute.For<IDistributedLock>();
        distributedLock
            .TryAcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Substitute.For<IAsyncDisposable>());
        services.AddSingleton(distributedLock);

        services.AddTransient<OutboxProcessorJob>();

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    private static OutboxMessage CreateEntityDeletedOutboxMessage(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId
    )
    {
        var @event = new EntityDeletedEvent(entityTypeKey, entityId, tenantId);
        return new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Type = typeof(EntityDeletedEvent).AssemblyQualifiedName!,
            Content = JsonSerializer.Serialize(@event, OutboxJsonOptions),
            OccurredOn = DateTime.UtcNow,
        };
    }

    [Theory]
    [InlineData("organization.team")]
    [InlineData("organization.branch")]
    public async Task ExecuteAsync_EntityDeletedOutboxMessage_ClearsEntityReferenceAndMarksProcessed(
        string entityTypeKey
    )
    {
        var databaseName = $"customfields-outbox-{Guid.NewGuid():N}";
        var tenantId = Guid.NewGuid();
        var deletedTargetId = Guid.NewGuid();
        var survivingTargetId = Guid.NewGuid();

        using var provider = BuildServiceProvider(databaseName);

        Guid clearedValueId;
        Guid untouchedValueId;
        Guid outboxMessageId;
        using (var seedScope = provider.CreateScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<CustomFieldsDbContext>();
            var clearedValue = new EntityFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                FieldDefinitionId = Guid.NewGuid(),
                FieldVersionId = Guid.NewGuid(),
                ValueTargetEntityTypeKey = entityTypeKey,
                ValueTargetEntityId = deletedTargetId,
            };
            var untouchedValue = new EntityFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                FieldDefinitionId = Guid.NewGuid(),
                FieldVersionId = Guid.NewGuid(),
                ValueTargetEntityTypeKey = entityTypeKey,
                ValueTargetEntityId = survivingTargetId,
            };
            var message = CreateEntityDeletedOutboxMessage(
                entityTypeKey,
                deletedTargetId,
                tenantId
            );

            clearedValueId = clearedValue.Id;
            untouchedValueId = untouchedValue.Id;
            outboxMessageId = message.Id;

            db.EntityFieldValues.AddRange(clearedValue, untouchedValue);
            db.OutboxMessages.Add(message);
            await db.SaveChangesAsync();
        }

        var job = provider.GetRequiredService<OutboxProcessorJob>();
        await job.ExecuteAsync(CancellationToken.None);

        using var verifyScope = provider.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<CustomFieldsDbContext>();

        var processedMessage = await verifyDb.OutboxMessages.SingleAsync(m =>
            m.Id == outboxMessageId
        );
        processedMessage.ProcessedOn.Should().NotBeNull();
        processedMessage.Error.Should().BeNull();
        processedMessage.RetryCount.Should().Be(0);

        var cleared = await verifyDb
            .EntityFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.Id == clearedValueId);
        cleared.ValueTargetEntityTypeKey.Should().BeNull();
        cleared.ValueTargetEntityId.Should().BeNull();

        var untouched = await verifyDb
            .EntityFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.Id == untouchedValueId);
        untouched.ValueTargetEntityTypeKey.Should().Be(entityTypeKey);
        untouched.ValueTargetEntityId.Should().Be(survivingTargetId);
    }

    [Fact]
    public async Task ExecuteAsync_RedeliveredEntityDeletedOutboxMessage_IsIdempotentNoOp()
    {
        var databaseName = $"customfields-outbox-redelivery-{Guid.NewGuid():N}";
        var tenantId = Guid.NewGuid();
        var deletedTargetId = Guid.NewGuid();

        using var provider = BuildServiceProvider(databaseName);

        Guid valueId;
        Guid secondMessageId;
        using (var seedScope = provider.CreateScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<CustomFieldsDbContext>();
            var value = new EntityFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                FieldDefinitionId = Guid.NewGuid(),
                FieldVersionId = Guid.NewGuid(),
                ValueTargetEntityTypeKey = "organization.team",
                ValueTargetEntityId = deletedTargetId,
            };
            valueId = value.Id;
            db.EntityFieldValues.Add(value);
            db.OutboxMessages.Add(
                CreateEntityDeletedOutboxMessage("organization.team", deletedTargetId, tenantId)
            );
            await db.SaveChangesAsync();
        }

        var job = provider.GetRequiredService<OutboxProcessorJob>();
        await job.ExecuteAsync(CancellationToken.None);

        using (var redeliveryScope = provider.CreateScope())
        {
            var db = redeliveryScope.ServiceProvider.GetRequiredService<CustomFieldsDbContext>();
            var duplicate = CreateEntityDeletedOutboxMessage(
                "organization.team",
                deletedTargetId,
                tenantId
            );
            secondMessageId = duplicate.Id;
            db.OutboxMessages.Add(duplicate);
            await db.SaveChangesAsync();
        }

        await job.ExecuteAsync(CancellationToken.None);

        using var verifyScope = provider.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<CustomFieldsDbContext>();

        var processedDuplicate = await verifyDb.OutboxMessages.SingleAsync(m =>
            m.Id == secondMessageId
        );
        processedDuplicate.ProcessedOn.Should().NotBeNull();
        processedDuplicate.Error.Should().BeNull();
        processedDuplicate.RetryCount.Should().Be(0);

        var retained = await verifyDb
            .EntityFieldValues.IgnoreQueryFilters()
            .SingleAsync(v => v.Id == valueId);
        retained.ValueTargetEntityTypeKey.Should().BeNull();
        retained.ValueTargetEntityId.Should().BeNull();
    }
}
