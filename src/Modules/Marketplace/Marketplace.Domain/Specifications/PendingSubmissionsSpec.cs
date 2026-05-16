using Ardalis.Specification;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;

namespace Marketplace.Domain.Specifications;

/// <summary>
/// Specification to find submissions in Manual Review status,
/// ordered by creation date (oldest first — FIFO review queue).
/// </summary>
public sealed class PendingSubmissionsSpec : Specification<AppSubmission>
{
    public PendingSubmissionsSpec()
    {
        Query.Where(s => s.Status == SubmissionStatus.InManualReview);
        Query.OrderBy(s => s.CreatedAt);
    }
}
