using Core.Application.Abstractions.Compliance;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Compliance;

/// <summary>
/// Identity-backed verifier for DSR subject existence, home-tenant ownership,
/// and protected-administrator safeguards.
/// </summary>
public sealed class IdentityDsrSubjectOwnershipVerifier(IdentityDbContext context)
    : IDsrSubjectOwnershipVerifier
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
                IsProtectedAdmin: false
            );
        }

        if (subjectType == SubjectType.Admin)
        {
            var admin = await context
                .Admins.AsNoTracking()
                .IgnoreQueryFilters()
                .Where(a => a.Id == subjectId && !a.IsDeleted)
                .Select(a => new { a.TenantId, a.IsProtected })
                .FirstOrDefaultAsync(ct);

            return admin is null
                ? new DsrSubjectOwnershipResult(false, null, false)
                : new DsrSubjectOwnershipResult(true, admin.TenantId, admin.IsProtected);
        }

        var user = await context
            .Users.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(u => u.Id == subjectId && !u.IsDeleted)
            .Select(u => new { u.TenantId })
            .FirstOrDefaultAsync(ct);

        return user is null
            ? new DsrSubjectOwnershipResult(false, null, false)
            : new DsrSubjectOwnershipResult(true, user.TenantId, false);
    }
}
