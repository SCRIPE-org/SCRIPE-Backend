using Ardalis.Specification;
using Marketplace.Domain.Entities;

namespace Marketplace.Domain.Specifications;

/// <summary>
/// Specification that performs full-text search across app listings.
/// Matches against name, description, and tagline fields.
/// Only returns published, non-withdrawn listings (storefront-safe).
/// Results are sorted: featured first, then by total installs (popularity).
/// </summary>
public sealed class ListingsBySearchSpec : Specification<AppListing>
{
    /// <summary>
    /// Initializes the specification with a search term.
    /// </summary>
    /// <param name="search">The text to search for (case-insensitive in most DB providers).</param>
    public ListingsBySearchSpec(string search)
    {
        Query.Where(l => l.IsPublished && l.WithdrawalReason == null);

        if (!string.IsNullOrWhiteSpace(search))
        {
            Query.Where(l =>
                l.Name.Contains(search)
                || l.Description.Contains(search)
                || l.Tagline.Contains(search)
            );
        }

        Query.OrderByDescending(l => l.IsFeatured).ThenByDescending(l => l.TotalInstalls);
    }
}
