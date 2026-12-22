using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Suspended administrator scenario seeding for lifecycle and moderation development verification.
/// </summary>
public partial class IdentityDevDataSeeder
{
    private static async Task SeedSuspendedPersonaAdminAsync(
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
                DevSeedConstants.AhlySuspendedAdminId,
                "Mostafa",
                "Fathy",
                "+201088887771",
                DevSeedConstants.AhlyBookingCoordinatorRoleId
            ),
            "CITY" => (
                DevSeedConstants.CitySuspendedAdminId,
                "Phil",
                "Jones",
                "+447911122233",
                DevSeedConstants.CityBookingCoordinatorRoleId
            ),
            "FALCON" => (
                DevSeedConstants.FalconSuspendedAdminId,
                "Khalid",
                "Al-Qasimi",
                "+971501112233",
                DevSeedConstants.FalconBookingCoordinatorRoleId
            ),
            "ACFC" => (
                DevSeedConstants.ArabContractorsSuspendedAdminId,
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

            Guid suspAdminId;
            if (existingSusp == null)
            {
                var suspAdmin = new global::Identity.Domain.Entities.User
                {
                    Id = suspendedInfo.Item1,
                    Username = suspUsername,
                    Email = suspEmail,
                    FirstName = suspendedInfo.Item2,
                    LastName = suspendedInfo.Item3,
                    PhoneNumber = suspendedInfo.Item4,
                    PasswordHash = hashedPassword,
                    TenantId = tenantId,
                    IsSuperAdmin = false,
                    IsProtected = false,
                    IsActive = false,
                    IsAccountActivated = false,
                    FailedLoginAttempts = 5,
                    LockoutEnd = DateTime.UtcNow.AddYears(1),
                    DeactivationReason = "Administrative Security Hold",
                    CreatedAt = DateTime.UtcNow.AddMonths(-6),
                };
                await context.Users.AddAsync(suspAdmin, ct);
                await context.SaveChangesAsync(ct);
                suspAdminId = suspAdmin.Id;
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
                existingSusp.DeactivationReason = "Administrative Security Hold";
                await context.SaveChangesAsync(ct);
                suspAdminId = existingSusp.Id;
            }

            if (
                !await context
                    .AdminRoles.IgnoreQueryFilters()
                    .AnyAsync(
                        ar => ar.AdminId == suspAdminId && ar.RoleId == suspendedInfo.Item5,
                        ct
                    )
            )
            {
                await context.AdminRoles.AddAsync(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = suspAdminId,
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
