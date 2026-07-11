using System.Linq.Expressions;
using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Specifications;

/// <summary>
      /// Search specification for Department entities.
      /// Filters by Name (case-insensitive contains).
      /// </summary>
public sealed class DepartmentSearchSpec : Specification<Department>
      {
      private readonly string _search;

      public DepartmentSearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<Department, bool>> ToExpression() =>
            e => e.Name.ToLower().Contains(_search);
            }