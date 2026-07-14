using System.Linq.Expressions;
using Core.Domain.Abstractions;
using WorkManagement.Domain.Entities;

namespace WorkManagement.Domain.Specifications;

/// <summary>
/// Search specification for WorkItem entities.
/// Matches (case-insensitive contains) on the task Title or Description.
/// </summary>
public sealed class WorkItemSearchSpec : Specification<WorkItem>
{
    private readonly string _search;

    public WorkItemSearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<WorkItem, bool>> ToExpression() =>
        e =>
            e.Title.ToLower().Contains(_search)
            || (e.Description != null && e.Description.ToLower().Contains(_search));
}
