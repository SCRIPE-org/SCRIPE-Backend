using Core.Application.Abstractions.Compliance;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Compliance;

/// <summary>
/// Restricts/unrestricts data processing for Identity module subjects.
/// Sets IsProcessingRestricted = true/false on User or CustomerAccount.
/// Idempotent.
/// </summary>
public class IdentityUserDataRestrictor(IdentityDbContext context) : IUserDataRestrictor
{
    /// <inheritdoc />
    public string ModuleName => "Identity";

    /// <inheritdoc />
    public async Task<RestrictionResult> RestrictUserDataAsync(
        Guid subjectId,
        SubjectType subjectType,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        try
        {
            if (subjectType == SubjectType.User)
            {
                var targetAdmin = await context
                    .Users.AsNoTracking()
                    .IgnoreQueryFilters()
                    .Where(a =>
                        a.Id == subjectId && (!tenantId.HasValue || a.TenantId == tenantId.Value)
                    )
                    .Select(a => new { a.IsProtected })
                    .FirstOrDefaultAsync(ct);

                if (targetAdmin is null)
                    return new RestrictionResult(ModuleName, Success: true);

                if (targetAdmin.IsProtected)
                    return new RestrictionResult(
                        ModuleName,
                        Success: false,
                        Error: "Protected administrators cannot be restricted."
                    );

                await context
                    .Users.IgnoreQueryFilters()
                    .Where(a =>
                        a.Id == subjectId
                        && !a.IsProtected
                        && (!tenantId.HasValue || a.TenantId == tenantId.Value)
                    )
                    .ExecuteUpdateAsync(
                        s => s.SetProperty(a => a.IsProcessingRestricted, true),
                        ct
                    );
            }
            else
            {
                await context
                    .CustomerAccounts.IgnoreQueryFilters()
                    .Where(u =>
                        u.Id == subjectId && (!tenantId.HasValue || u.TenantId == tenantId.Value)
                    )
                    .ExecuteUpdateAsync(
                        s => s.SetProperty(u => u.IsProcessingRestricted, true),
                        ct
                    );
            }

            return new RestrictionResult(ModuleName, Success: true);
        }
        catch (Exception ex)
        {
            return new RestrictionResult(ModuleName, Success: false, Error: ex.Message);
        }
    }

    /// <inheritdoc />
    public async Task<RestrictionResult> UnrestrictUserDataAsync(
        Guid subjectId,
        SubjectType subjectType,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        try
        {
            if (subjectType == SubjectType.User)
                await context
                    .Users.IgnoreQueryFilters()
                    .Where(a =>
                        a.Id == subjectId
                        && !a.IsProtected
                        && (!tenantId.HasValue || a.TenantId == tenantId.Value)
                    )
                    .ExecuteUpdateAsync(
                        s => s.SetProperty(a => a.IsProcessingRestricted, false),
                        ct
                    );
            else
                await context
                    .CustomerAccounts.IgnoreQueryFilters()
                    .Where(u =>
                        u.Id == subjectId && (!tenantId.HasValue || u.TenantId == tenantId.Value)
                    )
                    .ExecuteUpdateAsync(
                        s => s.SetProperty(u => u.IsProcessingRestricted, false),
                        ct
                    );

            return new RestrictionResult(ModuleName, Success: true);
        }
        catch (Exception ex)
        {
            return new RestrictionResult(ModuleName, Success: false, Error: ex.Message);
        }
    }
}
