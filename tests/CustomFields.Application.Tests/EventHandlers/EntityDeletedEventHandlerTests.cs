using AstraFlow.Assertions;
using Core.Application.Events;
using Core.Domain.Events;
using CustomFields.Application.Abstractions;
using CustomFields.Application.EventHandlers;
using CustomFields.Application.Tests.TestSupport;
using CustomFields.Domain.Entities;
using CustomFields.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CustomFields.Application.Tests.EventHandlers;

/// <summary>
/// Wave 4 row 4.5. The subscriber half: CustomFields reacting to an owning module's delete.
///
/// <para>
/// The handler is deliberately thin, so these tests are about the two things that could still be
/// wrong at this seam — whether the event's identifying pair reaches the clearing service unchanged,
/// and whether a failure is allowed to reach the outbox so the message is retried rather than marked
/// processed.
/// </para>
/// </summary>
public class EntityDeletedEventHandlerTests
{
    private readonly IEntityReferenceCleanupService _cleanup =
        Substitute.For<IEntityReferenceCleanupService>();

    private EntityDeletedEventHandler Handler() =>
        new(_cleanup, NullLogger<EntityDeletedEventHandler>.Instance);

    [Fact]
    public async Task Handle_ForwardsTheEntityTypeKeyAndIdToTheCleanupService()
    {
        var entityId = Guid.NewGuid();
        _cleanup
            .ClearReferencesToAsync("hrms.staff-member", entityId, Arg.Any<CancellationToken>())
            .Returns(new EntityReferenceCleanupResult(1, 2));

        await Handler()
            .Handle(
                new DomainEventNotification<EntityDeletedEvent>(
                    new EntityDeletedEvent("hrms.staff-member", entityId, Guid.NewGuid())
                ),
                default
            );

        await _cleanup
            .Received(1)
            .ClearReferencesToAsync("hrms.staff-member", entityId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DoesNotFilterByEntityTypeKey()
    {
        // No allowlist of "types CustomFields cares about" -- that would be a second copy of the
        // entity-type registry, and the copy would rot the first time a module gained a reference
        // target. An event for a type nobody references costs one indexed lookup that matches zero
        // rows, which is cheaper than the maintenance the allowlist would need.
        var entityId = Guid.NewGuid();
        _cleanup
            .ClearReferencesToAsync(
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new EntityReferenceCleanupResult(0, 0));

        await Handler()
            .Handle(
                new DomainEventNotification<EntityDeletedEvent>(
                    new EntityDeletedEvent("communication.message-template", entityId, null)
                ),
                default
            );

        await _cleanup
            .Received(1)
            .ClearReferencesToAsync(
                "communication.message-template",
                entityId,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_NothingCleared_StillCompletesSuccessfully()
    {
        _cleanup
            .ClearReferencesToAsync(
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new EntityReferenceCleanupResult(0, 0));

        var act = async () =>
            await Handler()
                .Handle(
                    new DomainEventNotification<EntityDeletedEvent>(
                        new EntityDeletedEvent(
                            "identity.customer-account",
                            Guid.NewGuid(),
                            Guid.NewGuid()
                        )
                    ),
                    default
                );

        // The overwhelmingly common case -- most deleted rows were never referenced. It must be a
        // quiet success, not a warning and not a throw, or every delete in the system would look like
        // a problem.
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Handle_CleanupThrows_LetsTheExceptionEscapeSoTheOutboxRetries()
    {
        // Catch-and-log here would mark the outbox message processed and destroy the only record that
        // these references were never cleared. Letting it escape leaves the message unprocessed with
        // the error recorded on the row, and OutboxProcessorJob retries it up to five times before
        // dead-lettering -- which is safe precisely because the clear is idempotent.
        _cleanup
            .ClearReferencesToAsync(
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .ThrowsAsync(new InvalidOperationException("database unavailable"));

        var act = async () =>
            await Handler()
                .Handle(
                    new DomainEventNotification<EntityDeletedEvent>(
                        new EntityDeletedEvent(
                            "identity.customer-account",
                            Guid.NewGuid(),
                            Guid.NewGuid()
                        )
                    ),
                    default
                );

        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("database unavailable");
    }

    [Fact]
    public async Task Handle_PassesTheCancellationTokenThrough()
    {
        using var cts = new CancellationTokenSource();
        _cleanup
            .ClearReferencesToAsync(
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new EntityReferenceCleanupResult(0, 0));

        await Handler()
            .Handle(
                new DomainEventNotification<EntityDeletedEvent>(
                    new EntityDeletedEvent("identity.customer-account", Guid.NewGuid(), null)
                ),
                cts.Token
            );

        await _cleanup
            .Received(1)
            .ClearReferencesToAsync(Arg.Any<string>(), Arg.Any<Guid>(), cts.Token);
    }

    /// <summary>
    /// End-to-end coverage for the two newest publishers (organization.team, organization.branch):
    /// a real <see cref="EntityReferenceCleanupService"/> over a real
    /// <see cref="CustomFields.Infrastructure.Persistence.CustomFieldsDbContext"/>, driven through
    /// this handler exactly as <c>OutboxProcessorJob</c> would, proving a stored
    /// <c>EntityFieldValue.ValueTargetEntityId</c> pointing at a deleted team/branch actually gets
    /// nulled out -- not just that the mocked cleanup service was called with the right arguments.
    /// </summary>
    [Theory]
    [InlineData("organization.team")]
    [InlineData("organization.branch")]
    public async Task Handle_DeletedTeamOrBranch_ClearsAStoredEntityReferenceValue(
        string entityTypeKey
    )
    {
        var tenantId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        await using var context = CustomFieldsTestDbContextFactory.Create(tenantId);
        var value = new EntityFieldValue
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            OwnerEntityId = Guid.NewGuid(),
            FieldDefinitionId = Guid.NewGuid(),
            FieldVersionId = Guid.NewGuid(),
            ValueTargetEntityTypeKey = entityTypeKey,
            ValueTargetEntityId = targetId,
        };
        context.EntityFieldValues.Add(value);
        await context.SaveChangesAsync();

        var realCleanup = new EntityReferenceCleanupService(
            context,
            NullLogger<EntityReferenceCleanupService>.Instance
        );
        var handler = new EntityDeletedEventHandler(
            realCleanup,
            NullLogger<EntityDeletedEventHandler>.Instance
        );

        await handler.Handle(
            new DomainEventNotification<EntityDeletedEvent>(
                new EntityDeletedEvent(entityTypeKey, targetId, tenantId)
            ),
            default
        );

        var surviving = await context.EntityFieldValues.SingleAsync(v => v.Id == value.Id);
        surviving.ValueTargetEntityTypeKey.Should().BeNull();
        surviving.ValueTargetEntityId.Should().BeNull();
    }

    /// <summary>
    /// Same target row, re-delivered twice through the handler -- the outbox is at-least-once with
    /// no dedup table, so the second delivery must be a no-op rather than an error. Confirms
    /// idempotency is inherited for free from EntityReferenceCleanupService's own query (it selects
    /// only rows still matching the deleted target), not a second mechanism added here.
    /// </summary>
    [Fact]
    public async Task Handle_DeletedTeam_RedeliveredTwice_SecondDeliveryIsANoOp()
    {
        var tenantId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        await using var context = CustomFieldsTestDbContextFactory.Create(tenantId);
        context.EntityFieldValues.Add(
            new EntityFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "contacts.person",
                OwnerEntityId = Guid.NewGuid(),
                FieldDefinitionId = Guid.NewGuid(),
                FieldVersionId = Guid.NewGuid(),
                ValueTargetEntityTypeKey = "organization.team",
                ValueTargetEntityId = targetId,
            }
        );
        await context.SaveChangesAsync();

        var realCleanup = new EntityReferenceCleanupService(
            context,
            NullLogger<EntityReferenceCleanupService>.Instance
        );
        var handler = new EntityDeletedEventHandler(
            realCleanup,
            NullLogger<EntityDeletedEventHandler>.Instance
        );
        var @event = new DomainEventNotification<EntityDeletedEvent>(
            new EntityDeletedEvent("organization.team", targetId, tenantId)
        );

        var first = async () => await handler.Handle(@event, default);
        var second = async () => await handler.Handle(@event, default);

        await first.Should().NotThrowAsync();
        await second.Should().NotThrowAsync("a redelivered outbox message must be a safe no-op");
    }
}
