using Ardalis.Specification;
using Marketplace.Domain.Entities;

namespace Marketplace.Domain.Specifications;

/// <summary>
/// Specification that filters app listings by developer profile ID.
/// Returns all listings belonging to a specific developer, ordered by
/// most recently created first. Used on the developer dashboard.
/// </summary>
public sealed class DeveloperListingsSpec : Specification<AppListing>
{
    /// <summary>
    /// Initializes the specification to filter listings by the given developer.
    /// </summary>
    /// <param name="developerProfileId">The developer profile ID to filter by.</param>
    public DeveloperListingsSpec(Guid developerProfileId)
    {
        Query.Where(l => l.DeveloperProfileId == developerProfileId);
        Query.OrderByDescending(l => l.CreatedAt);
    }
}
