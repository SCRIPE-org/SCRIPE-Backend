using Core.Domain.Entities;

namespace Communication.Domain.Interfaces;

/// <summary>
/// Provides the Communication-owned, cross-tenant candidate query used by the system retry job.
/// Admin-facing email queries must continue to use the tenant-scoped sent-email repository API.
/// </summary>
public interface ICommunicationEmailRetryRepository
{
    /// <summary>
    /// Retrieves a bounded batch of failed emails eligible for automatic retry.
    /// </summary>
    /// <param name="batchSize">Maximum number of rows to return (clamped to 1–100).</param>
    /// <param name="excludedTemplateKeys">Templates that must not be automatically resent.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<IReadOnlyList<SentEmailLog>> GetRetryableFailedEmailsAsync(
        int batchSize,
        IReadOnlyCollection<string> excludedTemplateKeys,
        DateTime retryClaimExpiresBefore,
        CancellationToken ct = default
    );

    /// <summary>
    /// Atomically claims a failed email for retry. Returns a tracked entity only for the worker
    /// that won the claim; the claim token is enforced when the caller saves the final status.
    /// </summary>
    Task<SentEmailLog?> TryClaimFailedEmailRetryAsync(
        Guid emailId,
        int expectedRetryCount,
        IReadOnlyCollection<string> excludedTemplateKeys,
        DateTime retryClaimExpiresBefore,
        DateTime claimedAt,
        CancellationToken ct = default
    );

    /// <summary>
    /// Releases a claim as part of the caller's final SaveChanges transaction.
    /// </summary>
    void ReleaseFailedEmailRetryClaim(SentEmailLog email);
}
