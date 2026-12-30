using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Contacts.Domain.Entities;

namespace Contacts.Domain.Specifications;

/// <summary>
/// Search specification for ContactMergeCandidate entities.
/// ContactMergeCandidate has no name; its only free-text field is the merge <c>Reason</c>,
/// which is the natural search target (case-insensitive contains). EF Core translates
/// this to a provider-neutral <c>LIKE</c> predicate.
/// </summary>
public sealed class MergeCandidateSearchSpec : Specification<ContactMergeCandidate>
{
    private readonly string _search;

    public MergeCandidateSearchSpec(string search) =>
        _search = (search ?? string.Empty).ToLowerInvariant();

    public override Expression<Func<ContactMergeCandidate, bool>> ToExpression() =>
        e => e.Reason != null && e.Reason.ToLower().Contains(_search);
}
