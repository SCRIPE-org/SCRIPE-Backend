using System.Linq.Expressions;
using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Specifications;

/// <summary>
/// Search specification for Branch entities.
/// Filters by Name (case-insensitive contains).
/// </summary>
public sealed class BranchSearchSpec : Specification<Branch>
{
    private readonly string _search;
    private readonly string _legacyNormalizedSearch;
    private readonly string _legacySearch;
    private readonly int _profileVersion;

    public BranchSearchSpec(
        string normalizedSearch,
        string legacyNormalizedSearch,
        int profileVersion,
        string legacySearch)
    {
        _search = normalizedSearch;
        _legacyNormalizedSearch = legacyNormalizedSearch;
        _profileVersion = profileVersion;
        _legacySearch = legacySearch;
    }

    public override Expression<Func<Branch, bool>> ToExpression() =>
          e => (e.SearchProfileVersion == _profileVersion &&
                e.NormalizedSearchName != null &&
                e.NormalizedSearchName.Contains(_search)) ||
               (e.SearchProfileVersion == 1 &&
                e.NormalizedSearchName != null &&
                e.NormalizedSearchName.Contains(_legacyNormalizedSearch)) ||
               ((e.SearchProfileVersion != _profileVersion && e.SearchProfileVersion != 1 ||
                 e.NormalizedSearchName == null) &&
                e.Name.ToLower().Contains(_legacySearch));
}
