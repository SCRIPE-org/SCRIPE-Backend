using Ardalis.Specification;
using Marketplace.Domain.Entities;

namespace Marketplace.Domain.Specifications;

/// <summary>
/// Specification that filters app listings by category using the
/// many-to-many <see cref="AppCategoryMapping"/> join table.
/// Optionally excludes unpublished/withdrawn listings for storefront use.
/// Results are sorted: featured first, then by rating, then by installs.
/// </summary>
public sealed class ListingsByCategorySpec : Specification<AppListing>
{
    /// <summary>
    /// Initializes the specification for a specific category.
    /// </summary>
    /// <param name="categoryId">The category ID to filter by.</param>
    /// <param name="includeUnpublished">If true, includes draft and withdrawn listings (admin view).</param>
    public ListingsByCategorySpec(Guid categoryId, bool includeUnpublished = false)
    {
        Query.Where(l => l.CategoryMappings.Any(c => c.AppCategoryId == categoryId));

        if (!includeUnpublished)
        {
            Query.Where(l => l.IsPublished && l.WithdrawalReason == null);
        }

        Query
            .OrderByDescending(l => l.IsFeatured)
            .ThenByDescending(l => l.AverageRating)
            .ThenByDescending(l => l.TotalInstalls);
    }
}
