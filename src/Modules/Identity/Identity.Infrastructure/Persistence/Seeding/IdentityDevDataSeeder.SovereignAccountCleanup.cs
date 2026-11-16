using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Sovereign account hygiene cleanup helpers for <see cref="IdentityDevDataSeeder"/>.
/// </summary>
public partial class IdentityDevDataSeeder
{
    /// <summary>
    /// Soft-deletes legacy synthetic passkeys, orphaned QA/UAT passkeys on seeded development
    /// administrators, and invalid non-BreakGlass self-delegations so login and Sudo flows stay clean.
    /// </summary>
    private static async Task PurgeStaleSovereignArtifactsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var devAdminIds = await context
            .Admins.IgnoreQueryFilters()
            .Where(a =>
                !a.IsDeleted
                && (
                    a.Id == DevSeedConstants.PlatformSuperAdminId
                    || a.Id == DevSeedConstants.AhlySuperAdminId
                    || a.Id == DevSeedConstants.CitySuperAdminId
                    || a.Id == DevSeedConstants.FalconSuperAdminId
                    || (
                        a.Email != null
                        && (
                            a.Email == "admin-seif@scripe.org"
                            || a.Email.EndsWith("@scripe-dev.local")
                        )
                    )
                )
            )
            .Select(a => a.Id)
            .ToListAsync(ct);

        foreach (
            var knownId in new[]
            {
                DevSeedConstants.PlatformSuperAdminId,
                DevSeedConstants.AhlySuperAdminId,
                DevSeedConstants.CitySuperAdminId,
                DevSeedConstants.FalconSuperAdminId,
            }
        )
        {
            if (!devAdminIds.Contains(knownId))
                devAdminIds.Add(knownId);
        }

        var staleFakePasskeys = await context
            .AdminPasskeys.IgnoreQueryFilters()
            .Where(p =>
                !p.IsDeleted
                && (
                    p.CredentialId.StartsWith("cred_apple_")
                    || p.CredentialId.StartsWith("cred_yubi_")
                    || (
                        devAdminIds.Contains(p.AdminId)
                        && (p.DeviceName.StartsWith("QA ") || p.DeviceName.StartsWith("UAT "))
                    )
                )
            )
            .ToListAsync(ct);

        foreach (var fake in staleFakePasskeys)
        {
            fake.IsDeleted = true;
            fake.DeletedAt = DateTime.UtcNow;
        }

        if (staleFakePasskeys.Count > 0)
        {
            logger.LogInformation(
                "Soft-deleted {Count} stale/QA passkey(s) across dev seed administrators",
                staleFakePasskeys.Count
            );
        }

        var staleSelfDelegations = await context
            .AdminDelegations.IgnoreQueryFilters()
            .Where(d =>
                !d.IsDeleted
                && d.PrincipalAdminId == d.DelegateAdminId
                && d.DelegationType != "BreakGlass"
            )
            .ToListAsync(ct);

        foreach (var selfDel in staleSelfDelegations)
        {
            selfDel.RevokedAtUtc ??= DateTime.UtcNow;
            selfDel.IsDeleted = true;
            selfDel.DeletedAt = DateTime.UtcNow;
        }
    }
}
