using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Specifications;

/// <summary>
/// Search specification for StaffMember entities.
/// Matches first name, last name, or email (case-insensitive contains).
/// </summary>
public sealed class StaffMemberSearchSpec : Specification<StaffMember>
{
    private readonly string _search;

    public StaffMemberSearchSpec(string search) => _search = (search ?? string.Empty).ToLowerInvariant();

    public override Expression<Func<StaffMember, bool>> ToExpression() =>
        e => e.FirstName.ToLower().Contains(_search)
          || e.LastName.ToLower().Contains(_search)
          || (e.Email != null && e.Email.ToLower().Contains(_search));
}
