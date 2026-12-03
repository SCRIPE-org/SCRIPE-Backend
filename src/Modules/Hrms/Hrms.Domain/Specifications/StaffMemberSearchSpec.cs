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
    private readonly bool _includeFullName;
    private readonly bool _includeFirstName;
    private readonly bool _includeLastName;
    private readonly bool _includeEmployeeCode;
    private readonly bool _includeEmail;

    public StaffMemberSearchSpec(string search, IReadOnlyList<string>? emailSearchAliases = null)
        : this(
            search,
            emailSearchAliases,
            includeFullName: true,
            includeFirstName: true,
            includeLastName: true,
            includeEmployeeCode: true,
            includeEmail: true
        ) { }

    public StaffMemberSearchSpec(
        string search,
        IReadOnlyList<string>? emailSearchAliases,
        bool includeFullName,
        bool includeFirstName,
        bool includeLastName,
        bool includeEmployeeCode,
        bool includeEmail
    )
    {
        _search = (search ?? string.Empty).ToLowerInvariant();
        var aliases =
            emailSearchAliases
                ?.Where(alias => !string.IsNullOrWhiteSpace(alias))
                .Take(2)
                .Select(alias => alias.ToLowerInvariant())
                .ToArray()
            ?? [];
        _emailAlias1 = aliases.ElementAtOrDefault(0);
        _emailAlias2 = aliases.ElementAtOrDefault(1);
        _includeFullName = includeFullName;
        _includeFirstName = includeFirstName;
        _includeLastName = includeLastName;
        _includeEmployeeCode = includeEmployeeCode;
        _includeEmail = includeEmail;
    }

    public override Expression<Func<StaffMember, bool>> ToExpression() =>
        e =>
            (_includeFullName && e.FullName != null && e.FullName.ToLower().Contains(_search))
            || (_includeFirstName && e.FirstName.ToLower().Contains(_search))
            || (_includeLastName && e.LastName.ToLower().Contains(_search))
            || (
                _includeFirstName
                && _includeLastName
                && ((e.FirstName + " " + e.LastName).ToLower().Contains(_search))
            )
            || (
                _includeEmployeeCode
                && !string.IsNullOrEmpty(e.EmployeeCode)
                && e.EmployeeCode.ToLower().Contains(_search)
            )
            || (
                _includeEmail
                && e.Email != null
                && (
                    e.Email.ToLower().Contains(_search)
                    || (_emailAlias1 != null && e.Email.ToLower() == _emailAlias1)
                    || (_emailAlias2 != null && e.Email.ToLower() == _emailAlias2)
                )
            );
}
