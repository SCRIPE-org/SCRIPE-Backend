using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="ExternalLogin"/> entities by admin ID and provider name.
/// </summary>
public sealed class ExternalLoginByAdminAndProviderSpec : Specification<ExternalLogin>
{
    private readonly Guid _adminId;
    private readonly string _providerName;

    /// <summary>
    /// Initializes a new instance of <see cref="ExternalLoginByAdminAndProviderSpec"/>.
    /// </summary>
    /// <param name="adminId">The admin identifier to match.</param>
    /// <param name="providerName">The external provider name to match.</param>
    public ExternalLoginByAdminAndProviderSpec(Guid adminId, string providerName)
    {
        _adminId = adminId;
        _providerName = providerName;
    }

    /// <summary>
    /// Builds the predicate expression matching external logins by admin ID and provider name.
    /// </summary>
    /// <returns>An expression matching <see cref="ExternalLogin"/> entities for the admin and provider.</returns>
    public override Expression<Func<ExternalLogin, bool>> ToExpression() =>
        e => e.AdminId == _adminId && e.ProviderName == _providerName;
}
