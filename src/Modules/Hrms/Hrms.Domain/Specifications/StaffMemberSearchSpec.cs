using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Specifications;

/// <summary>
/// Search specification for StaffMember entities.
/// Matches first name, last name, or email (case-insensitive contains). Optional full-email
/// aliases are exact, domain-equivalent comparisons supplied by the application search profile.
/// </summary>
public sealed class StaffMemberSearchSpec : Specification<StaffMember>
{
    private readonly string _search;
    private readonly string? _emailAlias1;
    private readonly string? _emailAlias2;

    public StaffMemberSearchSpec(string search, IReadOnlyList<string>? emailSearchAliases = null)
    {
        _search = (search ?? string.Empty).ToLowerInvariant();
        var aliases = emailSearchAliases?
            .Where(alias => !string.IsNullOrWhiteSpace(alias))
            .Take(2)
            .Select(alias => alias.ToLowerInvariant())
            .ToArray() ?? [];
        _emailAlias1 = aliases.ElementAtOrDefault(0);
        _emailAlias2 = aliases.ElementAtOrDefault(1);
    }

    public override Expression<Func<StaffMember, bool>> ToExpression() =>
        e => (e.FullName != null && e.FullName.ToLower().Contains(_search))
          || e.FirstName.ToLower().Contains(_search)
          || e.LastName.ToLower().Contains(_search)
          || ((e.FirstName + " " + e.LastName).ToLower().Contains(_search))
          || (!string.IsNullOrEmpty(e.EmployeeCode) && e.EmployeeCode.ToLower().Contains(_search))
          || (e.Email != null && (e.Email.ToLower().Contains(_search)
              || (_emailAlias1 != null && e.Email.ToLower() == _emailAlias1)
              || (_emailAlias2 != null && e.Email.ToLower() == _emailAlias2)));
}
