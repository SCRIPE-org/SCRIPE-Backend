using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters unused <see cref="OtpCode"/> entities by admin ID.
/// </summary>
public sealed class OtpUnusedByAdminSpec : Specification<OtpCode>
{
    private readonly Guid _adminId;

    /// <summary>
    /// Initializes a new instance of <see cref="OtpUnusedByAdminSpec"/>.
    /// </summary>
    /// <param name="adminId">The admin identifier to match.</param>
    public OtpUnusedByAdminSpec(Guid adminId) => _adminId = adminId;

    /// <summary>
    /// Builds the predicate expression matching unused OTP codes for the specified admin.
    /// </summary>
    /// <returns>An expression matching unused <see cref="OtpCode"/> entities by admin ID.</returns>
    public override Expression<Func<OtpCode, bool>> ToExpression() =>
        o => o.AdminId == _adminId && !o.IsUsed;
}
