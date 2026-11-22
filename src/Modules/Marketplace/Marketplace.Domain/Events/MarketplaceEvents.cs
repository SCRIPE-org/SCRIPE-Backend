namespace Marketplace.Domain.Events;

/// <summary>Raised when an app listing is published to the storefront.</summary>
/// <param name="AppListingId">The published listing ID.</param>
/// <param name="DeveloperProfileId">The developer who owns the listing.</param>
/// <summary>
/// Represents the AppPublishedEvent type.
/// </summary>
public record AppPublishedEvent(Guid AppListingId, Guid DeveloperProfileId) : DomainEvent;

/// <summary>Raised when an app listing is removed from the storefront.</summary>
/// <param name="AppListingId">The unpublished listing ID.</param>
/// <param name="Reason">Optional reason for unpublishing.</param>
/// <summary>
/// Represents the AppUnpublishedEvent type.
/// </summary>
public record AppUnpublishedEvent(Guid AppListingId, string? Reason) : DomainEvent;

/// <summary>Raised when a tenant purchases an app listing.</summary>
/// <param name="PurchaseId">The purchase record ID.</param>
/// <param name="AppListingId">The purchased listing.</param>
/// <param name="TenantId">The buying tenant.</param>
/// <param name="Amount">The purchase amount.</param>
/// <summary>
/// Represents the AppPurchasedEvent type.
/// </summary>
public record AppPurchasedEvent(Guid PurchaseId, Guid AppListingId, Guid TenantId, decimal Amount)
    : DomainEvent;

/// <summary>Raised when a new app submission is created for review.</summary>
/// <param name="SubmissionId">The submission record ID.</param>
/// <param name="AppListingId">The listing being submitted.</param>
/// <summary>
/// Represents the SubmissionCreatedEvent type.
/// </summary>
public record SubmissionCreatedEvent(Guid SubmissionId, Guid AppListingId) : DomainEvent;

/// <summary>Raised when an app submission is approved by a reviewer.</summary>
/// <param name="SubmissionId">The approved submission ID.</param>
/// <param name="AppListingId">The associated listing.</param>
/// <summary>
/// Represents the SubmissionApprovedEvent type.
/// </summary>
public record SubmissionApprovedEvent(Guid SubmissionId, Guid AppListingId) : DomainEvent;

/// <summary>Raised when an app submission is rejected by a reviewer.</summary>
/// <param name="SubmissionId">The rejected submission ID.</param>
/// <param name="AppListingId">The associated listing.</param>
/// <param name="Feedback">Reviewer feedback explaining the rejection.</param>
/// <summary>
/// Represents the SubmissionRejectedEvent type.
/// </summary>
public record SubmissionRejectedEvent(Guid SubmissionId, Guid AppListingId, string Feedback)
    : DomainEvent;

/// <summary>Raised when a developer payout is processed.</summary>
/// <param name="PayoutId">The payout record ID.</param>
/// <param name="DeveloperProfileId">The developer receiving the payout.</param>
/// <param name="Amount">The payout amount.</param>
/// <summary>
/// Represents the PayoutProcessedEvent type.
/// </summary>
public record PayoutProcessedEvent(Guid PayoutId, Guid DeveloperProfileId, decimal Amount)
    : DomainEvent;

/// <summary>Raised when a developer profile is verified by a platform admin.</summary>
/// <param name="DeveloperProfileId">The verified developer profile ID.</param>
/// <summary>
/// Represents the DeveloperVerifiedEvent type.
/// </summary>
public record DeveloperVerifiedEvent(Guid DeveloperProfileId) : DomainEvent;

/// <summary>Raised when a new app review is submitted.</summary>
/// <param name="ReviewId">The review record ID.</param>
/// <param name="AppListingId">The reviewed listing.</param>
/// <param name="TenantId">The reviewing tenant.</param>
/// <param name="Rating">The review rating (1-5).</param>
/// <summary>
/// Represents the ReviewCreatedEvent type.
/// </summary>
public record ReviewCreatedEvent(Guid ReviewId, Guid AppListingId, Guid TenantId, int Rating)
    : DomainEvent;

/// <summary>Raised when an app review is deleted (moderated or by user).</summary>
/// <param name="ReviewId">The deleted review ID.</param>
/// <param name="AppListingId">The associated listing.</param>
/// <summary>
/// Represents the ReviewDeletedEvent type.
/// </summary>
public record ReviewDeletedEvent(Guid ReviewId, Guid AppListingId) : DomainEvent;
