using System.Linq.Expressions;
using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Specifications;

/// <summary>
/// Search specification for Department entities.
/// Filters by Name, NameEn, NameAr, and Code (case-insensitive contains).
/// </summary>
public sealed class DepartmentSearchSpec : Specification<Department>
{
    private readonly string _search;
    private readonly bool _includeName;
    private readonly bool _includeNameEn;
    private readonly bool _includeNameAr;
    private readonly bool _includeCode;

    public DepartmentSearchSpec(string search)
        : this(
            search,
            includeName: true,
            includeNameEn: true,
            includeNameAr: true,
            includeCode: true
        ) { }

    public DepartmentSearchSpec(
        string search,
        bool includeName,
        bool includeNameEn,
        bool includeNameAr,
        bool includeCode
    )
    {
        _search = search.Trim().ToLowerInvariant();
        _includeName = includeName;
        _includeNameEn = includeNameEn;
        _includeNameAr = includeNameAr;
        _includeCode = includeCode;
    }

    public override Expression<Func<Department, bool>> ToExpression() =>
        e =>
            (_includeName && e.Name.ToLower().Contains(_search))
            || (_includeNameEn && e.NameEn.ToLower().Contains(_search))
            || (_includeNameAr && e.NameAr.ToLower().Contains(_search))
            || (_includeCode && e.Code.ToLower().Contains(_search));
}
