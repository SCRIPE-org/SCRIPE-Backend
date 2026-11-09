using AstraFlow.Mediator;
using AstraFlow.Testing;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Events;
using Entitlements.Application.EventHandlers;
using Entitlements.Domain.Events;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// Unit tests for Entitlements domain event handlers using AstraFlow v1.6.0
/// <see cref="NotificationHandlerTestHarness{TNotification}"/> and <see cref="FakePublisher"/>.
///
/// These tests validate:
/// - Side-effect handlers execute correctly against mocked services.
/// - Handlers are isolated from other infrastructure (pure unit tests).
/// - AstraFlow notification dispatch pattern (<see cref="DomainEventNotification{TEvent}"/>) works end-to-end.
/// </summary>
public sealed class DomainEventHandlerTests
{
    // ══════════════════════════════════════════════════════════════════
    //  Shared fixture helpers
    // ══════════════════════════════════════════════════════════════════

    private static InvoicePaidEventHandler BuildInvoicePaidHandler()
    {
        var invoiceRepo = Substitute.For<IInvoiceRepository>();
        var contactResolver = Substitute.For<ITenantAdminEmailResolver>();
        var tenantInfoResolver = Substitute.For<ITenantInfoResolver>();
        var subscriptionRepo = Substitute.For<ISubscriptionRepository>();
        var editionRepo = Substitute.For<IEditionRepository>();
        var emailSender = Substitute.For<IEmailSender>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var mediator = Substitute.For<ISender>();
        var urlResolver = Substitute.For<ITenantUrlResolver>();
        var logger = Substitute.For<ILogger<InvoicePaidEventHandler>>();

        // Simulate: tenant not found → handler should log warning and return early
        tenantInfoResolver
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((Core.Application.Abstractions.TenantBasicInfo?)null);

        return new InvoicePaidEventHandler(
            invoiceRepo,
            contactResolver,
            tenantInfoResolver,
            subscriptionRepo,
            editionRepo,
            emailSender,
            idEncryption,
            mediator,
            urlResolver,
            logger
        );
    }

    private static DomainEventNotification<InvoicePaidEvent> CreateInvoicePaidNotification(
        Guid? invoiceId = null,
        Guid? tenantId = null
    ) =>
        new(
            new InvoicePaidEvent(
                InvoiceId: invoiceId ?? Guid.NewGuid(),
                TenantId: tenantId ?? Guid.NewGuid(),
                Amount: 99.00m,
                GatewayTransactionId: "pi_test_123",
                InvoiceNumber: "INV-2025-001"
            )
        );

    // ══════════════════════════════════════════════════════════════════
    //  NotificationHandlerTestHarness<T> — AstraFlow v1.6.0
    // ══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Uses <see cref="NotificationHandlerTestHarness{TNotification}"/> to execute
    /// <see cref="InvoicePaidEventHandler"/> directly without building a DI container
    /// or going through the full mediator pipeline.
    /// </summary>
    [Fact]
    public async Task InvoicePaidEventHandler_WhenTenantNotFound_CompletesWithoutThrowing()
    {
        // Arrange — AstraFlow v1.6.0: NotificationHandlerTestHarness bypasses the pipeline
        var handler = BuildInvoicePaidHandler();
        var harness = new NotificationHandlerTestHarness<DomainEventNotification<InvoicePaidEvent>>(
            handler
        );
        var notification = CreateInvoicePaidNotification();

        // Act — side-effect-only handler must NEVER throw, even on missing data
        var act = async () => await harness.Handle(notification);

        // Assert
        await act.Should()
            .NotThrowAsync(
                because: "InvoicePaidEventHandler is a side-effect handler that logs and exits gracefully on missing tenant"
            );
    }

    [Fact]
    public async Task InvoicePaidEventHandler_Harness_CallsTenantInfoResolver()
    {
        // Arrange
        var invoiceRepo = Substitute.For<IInvoiceRepository>();
        var contactResolver = Substitute.For<ITenantAdminEmailResolver>();
        var tenantInfoResolver = Substitute.For<ITenantInfoResolver>();
        var subscriptionRepo = Substitute.For<ISubscriptionRepository>();
        var editionRepo = Substitute.For<IEditionRepository>();
        var emailSender = Substitute.For<IEmailSender>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        var mediator = Substitute.For<ISender>();
        var urlResolver = Substitute.For<ITenantUrlResolver>();
        var logger = Substitute.For<ILogger<InvoicePaidEventHandler>>();

        tenantInfoResolver
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((Core.Application.Abstractions.TenantBasicInfo?)null);

        var handler = new InvoicePaidEventHandler(
            invoiceRepo,
            contactResolver,
            tenantInfoResolver,
            subscriptionRepo,
            editionRepo,
            emailSender,
            idEncryption,
            mediator,
            urlResolver,
            logger
        );

        var tenantId = Guid.NewGuid();
        var harness = new NotificationHandlerTestHarness<DomainEventNotification<InvoicePaidEvent>>(
            handler
        );

        // Act
        await harness.Handle(CreateInvoicePaidNotification(tenantId: tenantId));

        // Assert — handler reached tenant resolution step
        await tenantInfoResolver.Received(1).GetByIdAsync(tenantId, Arg.Any<CancellationToken>());
    }

    // ══════════════════════════════════════════════════════════════════
    //  FakePublisher — AstraFlow v1.6.0 notification recording
    // ══════════════════════════════════════════════════════════════════

    [Fact]
    public async Task FakePublisher_ShouldHavePublished_AfterPublishingInvoicePaidNotification()
    {
        // Arrange — AstraFlow v1.6.0: FakePublisher records all published INotification instances
        var publisher = new FakePublisher();
        var notification = CreateInvoicePaidNotification();

        // Act
        await publisher.Publish(notification, CancellationToken.None);

        // Assert — AstraFlow v1.6.0 assertion helpers
        publisher.Notifications.ShouldHavePublished<DomainEventNotification<InvoicePaidEvent>>();
    }

    [Fact]
    public async Task FakePublisher_ShouldNotHavePublished_WhenNothingPublished()
    {
        // Arrange
        var publisher = new FakePublisher();

        // Assert — negative assertion helper verifies zero publications
        publisher.Notifications.ShouldNotHavePublished<DomainEventNotification<InvoicePaidEvent>>();
    }

    [Fact]
    public async Task FakePublisher_SinglePublished_CanAccessNotificationData()
    {
        // Arrange
        var publisher = new FakePublisher();
        var invoiceId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        await publisher.Publish(
            new DomainEventNotification<InvoicePaidEvent>(
                new InvoicePaidEvent(invoiceId, tenantId, 49.99m, null, "INV-2025-003")
            ),
            CancellationToken.None
        );

        // Act — AstraFlow v1.6.0: SinglePublished asserts exactly-one and returns it
        var recorded = publisher.Notifications.SinglePublished<
            DomainEventNotification<InvoicePaidEvent>
        >();

        // Assert — cast from INotification to DomainEventNotification<T>
        var typed = (DomainEventNotification<InvoicePaidEvent>)recorded.Notification;
        typed.Event.InvoiceId.Should().Be(invoiceId);
        typed.Event.TenantId.Should().Be(tenantId);
        typed.Event.Amount.Should().Be(49.99m);
        typed.Event.InvoiceNumber.Should().Be("INV-2025-003");
    }

    [Fact]
    public async Task FakePublisher_RecordsMultipleDistinctEventTypes_Independently()
    {
        // Arrange
        var publisher = new FakePublisher();
        var tenantId = Guid.NewGuid();

        // Act — publish two distinct event types
        await publisher.Publish(
            new DomainEventNotification<InvoicePaidEvent>(
                new InvoicePaidEvent(Guid.NewGuid(), tenantId, 100m, null, "INV-001")
            ),
            CancellationToken.None
        );

        await publisher.Publish(
            new DomainEventNotification<InvoiceCreatedEvent>(
                new InvoiceCreatedEvent(Guid.NewGuid(), tenantId, 200m, "INV-002")
            ),
            CancellationToken.None
        );

        // Assert — each type is independently assertable; PaymentFailed was never published
        publisher.Notifications.ShouldHavePublished<DomainEventNotification<InvoicePaidEvent>>();
        publisher.Notifications.ShouldHavePublished<DomainEventNotification<InvoiceCreatedEvent>>();
        publisher.Notifications.ShouldNotHavePublished<
            DomainEventNotification<PaymentFailedEvent>
        >();
    }

    [Fact]
    public async Task FakePublisher_WithOnPublishCallback_ExecutesHandlerLogic()
    {
        // Arrange — AstraFlow v1.6.0: FakePublisher can run a delegate when a notification is received
        var handlerWasInvoked = false;
        var publisher = new FakePublisher().OnPublish<DomainEventNotification<InvoicePaidEvent>>(
            (notification, ct) =>
            {
                handlerWasInvoked = true;
                return Task.CompletedTask;
            }
        );

        // Act
        await publisher.Publish(CreateInvoicePaidNotification(), CancellationToken.None);

        // Assert
        handlerWasInvoked
            .Should()
            .BeTrue(
                because: "FakePublisher.OnPublish<T> callback must be invoked when notification is published"
            );
        publisher.Notifications.ShouldHavePublished<DomainEventNotification<InvoicePaidEvent>>();
    }
}
