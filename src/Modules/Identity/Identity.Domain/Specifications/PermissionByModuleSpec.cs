using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters non-deleted <see cref="Permission"/> entities by required module.
/// </summary>
public sealed class PermissionByModuleSpec : Specification<Permission>
{
    private readonly string _module;

    /// <summary>
    /// Initializes a new instance of <see cref="PermissionByModuleSpec"/>.
    /// </summary>
    /// <param name="module">The required module name to match.</param>
    public PermissionByModuleSpec(string module) => _module = module;

    /// <summary>
    /// Builds the predicate expression matching non-deleted permissions for the specified module.
    /// </summary>
    /// <returns>An expression matching <see cref="Permission"/> entities by required module.</returns>
    public override Expression<Func<Permission, bool>> ToExpression() =>
        p => p.RequiredModule == _module && !p.IsDeleted;
}
