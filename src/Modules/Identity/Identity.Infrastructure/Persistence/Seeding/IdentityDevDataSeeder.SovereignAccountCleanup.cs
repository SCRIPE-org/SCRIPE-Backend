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
    /// operators, and invalid non-BreakGlass self-delegations so login and Sudo flows stay clean.
    /// </summary>
    private static async Task PurgeStaleSovereignArtifactsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var platformSuperUserId = await ResolvePlatformSuperUserIdAsync(context, ct);
        var devUserIds = await context
            .Users.IgnoreQueryFilters()
            .Where(a =>
                !a.IsDeleted
                && (
                    (platformSuperUserId != Guid.Empty && a.Id == platformSuperUserId)
                    || a.Id == DevSeedConstants.AhlySuperUserId
                    || a.Id == DevSeedConstants.CitySuperUserId
                    || a.Id == DevSeedConstants.FalconSuperUserId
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

        var knownIds = new List<Guid>
        {
            DevSeedConstants.AhlySuperUserId,
            DevSeedConstants.CitySuperUserId,
            DevSeedConstants.FalconSuperUserId,
        };
        if (platformSuperUserId != Guid.Empty)
        {
            knownIds.Insert(0, platformSuperUserId);
        }

        foreach (var knownId in knownIds)
        {
            if (!devUserIds.Contains(knownId))
                devUserIds.Add(knownId);
        }

        var staleFakePasskeys = await context
            .UserPasskeys.IgnoreQueryFilters()
            .Where(p =>
                !p.IsDeleted
                && (
                    p.CredentialId.StartsWith("cred_apple_")
                    || p.CredentialId.StartsWith("cred_yubi_")
                    || (
                        devUserIds.Contains(p.UserId)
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
                "Soft-deleted {Count} stale/QA passkey(s) across dev seed operators",
                staleFakePasskeys.Count
            );
        }

        var staleSelfDelegations = await context
            .UserDelegations.IgnoreQueryFilters()
            .Where(d =>
                !d.IsDeleted
                && d.PrincipalUserId == d.DelegateUserId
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
