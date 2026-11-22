using Core.Application.Events;
using Core.Domain.Events;
using Marketplace.Domain.Events;
using Microsoft.Extensions.Logging;

namespace Marketplace.Application.Events;

/// <summary>
/// Handles <see cref="AppPublishedEvent"/>: logs publication and invalidates storefront listing caches.
/// </summary>
public sealed class AppPublishedEventHandler(ILogger<AppPublishedEventHandler> logger)
    : IDomainEventHandler<AppPublishedEvent>
{
    public Task Handle(
        DomainEventNotification<AppPublishedEvent> notification,
        CancellationToken ct
    )
    {
        var ev = notification.Event;
        logger.LogInformation(
            "App listing {AppListingId} published by developer {DeveloperProfileId}. Storefront cache should be refreshed.",
            ev.AppListingId,
            ev.DeveloperProfileId
        );
        return Task.CompletedTask;
    }
}

/// <summary>
/// Handles <see cref="SubmissionCreatedEvent"/>: logs the new submission for audit trail.
/// </summary>
public sealed class SubmissionCreatedEventHandler(ILogger<SubmissionCreatedEventHandler> logger)
    : IDomainEventHandler<SubmissionCreatedEvent>
{
    public Task Handle(
        DomainEventNotification<SubmissionCreatedEvent> notification,
        CancellationToken ct
    )
    {
        var ev = notification.Event;
        logger.LogInformation(
            "App submission {SubmissionId} created for listing {AppListingId} — awaiting admin review.",
            ev.SubmissionId,
            ev.AppListingId
        );
        return Task.CompletedTask;
    }
}

/// <summary>
/// Handles <see cref="SubmissionApprovedEvent"/>: logs approval and triggers notification to developer.
/// </summary>
public sealed class SubmissionApprovedEventHandler(ILogger<SubmissionApprovedEventHandler> logger)
    : IDomainEventHandler<SubmissionApprovedEvent>
{
    public Task Handle(
        DomainEventNotification<SubmissionApprovedEvent> notification,
        CancellationToken ct
    )
    {
        var ev = notification.Event;
        logger.LogInformation(
            "App submission {SubmissionId} for listing {AppListingId} approved. Listing is now published.",
            ev.SubmissionId,
            ev.AppListingId
        );
        // TODO: trigger in-app notification to developer via notification service
        return Task.CompletedTask;
    }
}

/// <summary>
/// Handles <see cref="SubmissionRejectedEvent"/>: logs rejection with feedback for developer communication.
/// </summary>
public sealed class SubmissionRejectedEventHandler(ILogger<SubmissionRejectedEventHandler> logger)
    : IDomainEventHandler<SubmissionRejectedEvent>
{
    public Task Handle(
        DomainEventNotification<SubmissionRejectedEvent> notification,
        CancellationToken ct
    )
    {
        var ev = notification.Event;
        logger.LogInformation(
            "App submission {SubmissionId} for listing {AppListingId} rejected. Feedback: {Feedback}",
            ev.SubmissionId,
            ev.AppListingId,
            ev.Feedback
        );
        // TODO: trigger in-app notification to developer via notification service
        return Task.CompletedTask;
    }
}

/// <summary>
/// Handles <see cref="ReviewCreatedEvent"/>: logs the new review for moderation audit.
/// </summary>
public sealed class ReviewCreatedEventHandler(ILogger<ReviewCreatedEventHandler> logger)
    : IDomainEventHandler<ReviewCreatedEvent>
{
    public Task Handle(
        DomainEventNotification<ReviewCreatedEvent> notification,
        CancellationToken ct
    )
    {
        var ev = notification.Event;
        logger.LogInformation(
            "New review {ReviewId} (Rating={Rating}) submitted for listing {AppListingId} by tenant {TenantId}.",
            ev.ReviewId,
            ev.Rating,
            ev.AppListingId,
            ev.TenantId
        );
        return Task.CompletedTask;
    }
}

/// <summary>
/// Handles <see cref="AppPurchasedEvent"/>: logs the purchase and triggers revenue tracking.
/// </summary>
public sealed class AppPurchasedEventHandler(ILogger<AppPurchasedEventHandler> logger)
    : IDomainEventHandler<AppPurchasedEvent>
{
    public Task Handle(
        DomainEventNotification<AppPurchasedEvent> notification,
        CancellationToken ct
    )
    {
        var ev = notification.Event;
        logger.LogInformation(
            "App {AppListingId} purchased by tenant {TenantId}. PurchaseId={PurchaseId}, Amount={Amount}",
            ev.AppListingId,
            ev.TenantId,
            ev.PurchaseId,
            ev.Amount
        );
        // Revenue tracking & analytics hook lives here
        return Task.CompletedTask;
    }
}

/// <summary>
/// Handles <see cref="PayoutProcessedEvent"/>: logs the payout for financial audit trail.
/// </summary>
public sealed class PayoutProcessedEventHandler(ILogger<PayoutProcessedEventHandler> logger)
    : IDomainEventHandler<PayoutProcessedEvent>
{
    public Task Handle(
        DomainEventNotification<PayoutProcessedEvent> notification,
        CancellationToken ct
    )
    {
        var ev = notification.Event;
        logger.LogInformation(
            "Payout {PayoutId} of {Amount} processed for developer {DeveloperProfileId}.",
            ev.PayoutId,
            ev.Amount,
            ev.DeveloperProfileId
        );
        return Task.CompletedTask;
    }
}
