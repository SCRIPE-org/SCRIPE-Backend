using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Specifications;

// ─── Edition Specifications ─────────────────────────────────────

/// <summary>
/// Search editions by name or description (case-insensitive).
/// </summary>
public sealed class EditionSearchSpec : Specification<Edition>
{
    private readonly string _search;

    public EditionSearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<Edition, bool>> ToExpression() =>
        e =>
            e.Name.ToLower().Contains(_search)
            || (e.Description != null && e.Description.ToLower().Contains(_search));
}

/// <summary>
/// Filters editions by active status.
/// </summary>
public sealed class EditionActiveSpec : Specification<Edition>
{
    public override Expression<Func<Edition, bool>> ToExpression() => e => e.IsActive;
}

/// <summary>
/// Filters editions by tier level.
/// </summary>
public sealed class EditionByTierSpec : Specification<Edition>
{
    private readonly int _tierLevel;

    public EditionByTierSpec(int tierLevel) => _tierLevel = tierLevel;

    public override Expression<Func<Edition, bool>> ToExpression() =>
        e => e.TierLevel == _tierLevel;
}
