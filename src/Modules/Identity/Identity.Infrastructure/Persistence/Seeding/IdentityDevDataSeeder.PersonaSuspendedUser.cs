using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Suspended operator scenario seeding for lifecycle and moderation development verification.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SeedSuspendedPersonaUserAsync(
        IdentityDbContext context,
        Guid tenantId,
        string tenantCode,
        string hashedPassword,
        ILogger logger,
        CancellationToken ct
    )
    {
        // 7. Suspended Staff Account (Security lockout & deactivation testing)
        var suspendedInfo = tenantCode switch
        {
            "AHLY" => (
                DevSeedConstants.AhlySuspendedUserId,
                "Mostafa",
                "Fathy",
                "+201088887771",
                DevSeedConstants.AhlyBookingCoordinatorRoleId
            ),
            "CITY" => (
                DevSeedConstants.CitySuspendedUserId,
                "Phil",
                "Jones",
                "+447911122233",
                DevSeedConstants.CityBookingCoordinatorRoleId
            ),
            "FALCON" => (
                DevSeedConstants.FalconSuspendedUserId,
                "Khalid",
                "Al-Qasimi",
                "+971501112233",
                DevSeedConstants.FalconBookingCoordinatorRoleId
            ),
            "ACFC" => (
                DevSeedConstants.ArabContractorsSuspendedUserId,
                "Hatem",
                "Soliman",
                "+201188887771",
                DevSeedConstants.ArabContractorsBookingCoordinatorRoleId
            ),
            _ => default,
        };

        if (suspendedInfo != default)
        {
            var suspUsername = $"{tenantCode.ToLower()}suspended";
            var suspEmail = $"{tenantCode.ToLower()}.suspended@scripe-dev.local";

            var existingSusp = await context
                .Users.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    a =>
                        a.Id == suspendedInfo.Item1
                        || a.Username == suspUsername
                        || (a.TenantId == tenantId && a.Email == suspEmail),
                    ct
                );

            Guid suspUserId;
            if (existingSusp == null)
            {
                var suspUser = new global::Identity.Domain.Entities.User
                {
                    Id = suspendedInfo.Item1,
                    Username = suspUsername,
                    Email = suspEmail,
                    FirstName = suspendedInfo.Item2,
                    LastName = suspendedInfo.Item3,
                    PhoneNumber = suspendedInfo.Item4,
                    PasswordHash = hashedPassword,
                    TenantId = tenantId,
                    IsSuperUser = false,
                    IsProtected = false,
                    IsActive = false,
                    IsAccountActivated = false,
                    FailedLoginAttempts = 5,
                    LockoutEnd = DateTime.UtcNow.AddYears(1),
                    DeactivationReason = "Operational Security Hold",
                    CreatedAt = DateTime.UtcNow.AddMonths(-6),
                };
                await context.Users.AddAsync(suspUser, ct);
                await context.SaveChangesAsync(ct);
                suspUserId = suspUser.Id;
                logger.LogInformation(
                    "Seeded Suspended Staff Account: {Email} (Deactivated, Locked Out)",
                    suspEmail
                );
            }
            else
            {
                existingSusp.PasswordHash = hashedPassword;
                existingSusp.IsActive = false;
                existingSusp.IsAccountActivated = false;
                existingSusp.IsProtected = false;
                existingSusp.FailedLoginAttempts = 5;
                existingSusp.LockoutEnd = DateTime.UtcNow.AddYears(1);
                existingSusp.DeactivationReason = "Operational Security Hold";
                await context.SaveChangesAsync(ct);
                suspUserId = existingSusp.Id;
            }

            if (
                !await context
                    .UserRoles.IgnoreQueryFilters()
                    .AnyAsync(
                        ar => ar.UserId == suspUserId && ar.RoleId == suspendedInfo.Item5,
                        ct
                    )
            )
            {
                await context.UserRoles.AddAsync(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        UserId = suspUserId,
                        RoleId = suspendedInfo.Item5,
                        TenantId = tenantId,
                        InheritToChildren = false,
                        IsActive = false,
                        CreatedAt = DateTime.UtcNow.AddMonths(-6),
                    },
                    ct
                );
                await context.SaveChangesAsync(ct);
            }
        }
    }
}
