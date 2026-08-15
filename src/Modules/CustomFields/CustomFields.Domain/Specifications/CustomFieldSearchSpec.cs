using System.Linq.Expressions;
using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Specifications;

/// <summary>
/// Search specification for CustomField definitions.
/// Matches (case-insensitive contains) on the machine key, the English/Arabic
/// labels, or the entity-type key this field extends.
/// </summary>
public sealed class CustomFieldSearchSpec : Specification<CustomField>
{
    private readonly string _search;

    public CustomFieldSearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<CustomField, bool>> ToExpression() =>
        e =>
            e.Key.ToLower().Contains(_search)
            || e.LabelEn.ToLower().Contains(_search)
            || (e.LabelAr != null && e.LabelAr.ToLower().Contains(_search))
            || e.EntityTypeKey.ToLower().Contains(_search);
}
