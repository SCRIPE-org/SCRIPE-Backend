using Core.Domain.Abstractions;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;

namespace Marketplace.Domain.Interfaces;

/// <summary>
/// Repository contract for <see cref="AppSubmission"/> persistence operations.
/// Supports the app review workflow with status-filtered queries and
/// duplicate submission detection.
/// </summary>
public interface IAppSubmissionRepository : IRepository<AppSubmission, Guid>
{
    /// <summary>
    /// Retrieves a submission by ID including its review task navigation.
    /// </summary>
    /// <param name="id">The submission ID.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The fully-loaded submission, or null if not found.</returns>
    Task<AppSubmission?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Checks if there is already a pending (non-terminal) submission for a listing.
    /// Used to prevent duplicate submissions while one is still under review.
    /// </summary>
    /// <param name="appListingId">The listing to check.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The pending submission, or null if none exists.</returns>
    Task<AppSubmission?> GetPendingByListingAsync(
        Guid appListingId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns a paginated list of submissions, optionally filtered by review status.
    /// Used by the admin review queue dashboard.
    /// </summary>
    /// <param name="page">1-based page number.</param>
    /// <param name="pageSize">Maximum items per page.</param>
    /// <param name="status">Optional status filter (null = all statuses).</param>
    /// <param name="developerProfileId">Optional owning developer profile filter for tenant isolation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A tuple of matching submissions and total count for pagination.</returns>
    Task<(List<AppSubmission> Items, int Total)> GetPagedAsync(
        int page,
        int pageSize,
        SubmissionStatus? status,
        CancellationToken ct = default,
        Guid? developerProfileId = null
    );
}
