using System.Linq.Expressions;
using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Specifications;

/// <summary>
/// Searches branch names across current and retained normalization profiles while preserving a raw-name
/// fallback for rows that predate normalized-key backfill.
/// </summary>
public sealed class BranchSearchSpec : Specification<Branch>
{
    private readonly string _search;
    private readonly string _previousNormalizedSearch;
    private readonly string _legacyNormalizedSearch;
    private readonly string _legacySearch;
    private readonly int _profileVersion;
    private readonly int _previousProfileVersion;

    public BranchSearchSpec(
        string normalizedSearch,
        string previousNormalizedSearch,
        string legacyNormalizedSearch,
        int profileVersion,
        int previousProfileVersion,
        string legacySearch
    )
    {
        _search = normalizedSearch;
        _previousNormalizedSearch = previousNormalizedSearch;
        _legacyNormalizedSearch = legacyNormalizedSearch;
        _profileVersion = profileVersion;
        _previousProfileVersion = previousProfileVersion;
        _legacySearch = legacySearch;
    }

    public override Expression<Func<Branch, bool>> ToExpression() =>
        e =>
            (
                e.SearchProfileVersion == _profileVersion
                && e.NormalizedSearchName != null
                && e.NormalizedSearchName.Contains(_search)
            )
            || (
                e.SearchProfileVersion == _previousProfileVersion
                && e.NormalizedSearchName != null
                && e.NormalizedSearchName.Contains(_previousNormalizedSearch)
            )
            || (
                e.SearchProfileVersion == 1
                && e.NormalizedSearchName != null
                && e.NormalizedSearchName.Contains(_legacyNormalizedSearch)
            )
            || (
                (
                    e.SearchProfileVersion != _profileVersion
                        && e.SearchProfileVersion != _previousProfileVersion
                        && e.SearchProfileVersion != 1
                    || e.NormalizedSearchName == null
                ) && e.Name.ToLower().Contains(_legacySearch)
            );
}
