using Core.Application.Abstractions.Compliance;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Compliance;

/// <summary>
/// Restricts/unrestricts data processing for Identity module subjects.
/// Sets IsProcessingRestricted = true/false on Admin or User.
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
        CancellationToken ct = default
    )
    {
        try
        {
            if (subjectType == SubjectType.Admin)
                await context
                    .Admins.Where(a => a.Id == subjectId)
                    .ExecuteUpdateAsync(
                        s => s.SetProperty(a => a.IsProcessingRestricted, true),
                        ct
                    );
            else
                await context
                    .Users.Where(u => u.Id == subjectId)
                    .ExecuteUpdateAsync(
                        s => s.SetProperty(u => u.IsProcessingRestricted, true),
                        ct
                    );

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
        CancellationToken ct = default
    )
    {
        try
        {
            if (subjectType == SubjectType.Admin)
                await context
                    .Admins.Where(a => a.Id == subjectId)
                    .ExecuteUpdateAsync(
                        s => s.SetProperty(a => a.IsProcessingRestricted, false),
                        ct
                    );
            else
                await context
                    .Users.Where(u => u.Id == subjectId)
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
