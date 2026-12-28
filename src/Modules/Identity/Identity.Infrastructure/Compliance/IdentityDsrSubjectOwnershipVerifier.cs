using Core.Application.Abstractions.Compliance;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Compliance;

/// <summary>
/// Identity-backed verifier for DSR subject existence, home-tenant ownership,
/// and protected-operator safeguards.
/// </summary>
public sealed class IdentityDsrSubjectOwnershipVerifier(
    IdentityDbContext context,
    IRlsElevationScope? rlsElevation = null
) : IDsrSubjectOwnershipVerifier
{
    /// <inheritdoc />
    public async Task<DsrSubjectOwnershipResult> VerifySubjectAsync(
        Guid subjectId,
        SubjectType subjectType,
        CancellationToken ct = default
    )
    {
        if (subjectId == Guid.Empty)
        {
            return new DsrSubjectOwnershipResult(
                Exists: false,
                HomeTenantId: null,
                IsProtectedUser: false
            );
        }

        using var rlsScope = rlsElevation?.Begin(
            RlsElevationReason.ComplianceDsr,
            "IdentityDsrSubjectOwnershipVerifier.VerifySubject"
        )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.ComplianceDsr,
                "IdentityDsrSubjectOwnershipVerifier.VerifySubject"
            );

        if (subjectType == SubjectType.User)
        {
            var operationalUser = await context
                .Users.AsNoTracking()
                .IgnoreQueryFilters()
                .Where(a => a.Id == subjectId && !a.IsDeleted)
                .Select(a => new { a.TenantId, a.IsProtected })
                .FirstOrDefaultAsync(ct);

            return operationalUser is null
                ? new DsrSubjectOwnershipResult(false, null, false)
                : new DsrSubjectOwnershipResult(
                    true,
                    operationalUser.TenantId,
                    operationalUser.IsProtected
                );
        }

        var customerAccount = await context
            .CustomerAccounts.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(u => u.Id == subjectId && !u.IsDeleted)
            .Select(u => new { u.TenantId })
            .FirstOrDefaultAsync(ct);

        return customerAccount is null
            ? new DsrSubjectOwnershipResult(false, null, false)
            : new DsrSubjectOwnershipResult(true, customerAccount.TenantId, false);
    }
}
