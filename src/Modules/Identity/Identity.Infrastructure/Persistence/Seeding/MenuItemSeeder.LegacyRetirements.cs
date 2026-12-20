using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Legacy navigation item retirement helpers for PartyKernel and Venue workspaces.
/// </summary>
public static partial class MenuItemSeeder
{
    /// <summary>
    /// Safely retires the 6 raw join-table CRUD menu items in the "party-kernel" workspace
    /// and ensures roles with access to "parties" also receive access to "contacts-overview".
    /// </summary>
    /// <param name="context">The Identity database context.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task representing the asynchronous retirement operation.</returns>
    public static async Task RetireLegacyPartyKernelMenuItemsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var partyWorkspace = await context
            .Workspaces.AsNoTracking()
            .FirstOrDefaultAsync(w => w.Key.ToLower() == "party-kernel", ct);

        if (partyWorkspace == null)
            return;

        var overviewItem = await context
            .MenuItems.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                m =>
                    m.WorkspaceId == partyWorkspace.Id
                    && m.Slug.ToLower() == "contacts-overview"
                    && !m.IsDeleted,
                ct
            );

        var directoryItem = await context
            .MenuItems.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                m =>
                    m.WorkspaceId == partyWorkspace.Id
                    && m.Slug.ToLower() == "parties"
                    && !m.IsDeleted,
                ct
            );

        var retiredSlugs = new[]
        {
            "party-people",
            "party-organizations",
            "party-roles",
            "party-relationships",
            "contact-points",
            "merge-candidates",
        };

        var legacyItems = await context
            .MenuItems.IgnoreQueryFilters()
            .Where(m =>
                m.WorkspaceId == partyWorkspace.Id
                && m.IsSystem
                && retiredSlugs.Contains(m.Slug.ToLower())
                && !m.IsDeleted
            )
            .ToListAsync(ct);

        var changed = false;

        foreach (var legacyItem in legacyItems)
        {
            legacyItem.IsActive = false;
            legacyItem.IsDeleted = true;
            legacyItem.DeletedAt = DateTime.UtcNow;
            changed = true;
        }

        if (overviewItem != null && directoryItem != null)
        {
            var directoryRoles = await context
                .RoleMenuItems.IgnoreQueryFilters()
                .Where(rm => rm.MenuItemId == directoryItem.Id && !rm.IsDeleted)
                .Select(rm => rm.RoleId)
                .Distinct()
                .ToListAsync(ct);

            foreach (var roleId in directoryRoles)
            {
                var hasOverview = await context
                    .RoleMenuItems.IgnoreQueryFilters()
                    .AnyAsync(
                        rm =>
                            rm.RoleId == roleId
                            && rm.MenuItemId == overviewItem.Id
                            && !rm.IsDeleted,
                        ct
                    );

                if (!hasOverview)
                {
                    await context.RoleMenuItems.AddAsync(
                        new RoleMenuItem
                        {
                            Id = Guid.NewGuid(),
                            RoleId = roleId,
                            MenuItemId = overviewItem.Id,
                            CreatedAt = DateTime.UtcNow,
                        },
                        ct
                    );
                    changed = true;
                }
            }
        }

        if (changed)
        {
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "PartyKernel menu reconciliation complete: retired {Count} raw join-table items.",
                legacyItems.Count
            );
        }
    }

    /// <summary>
    /// Safely retires the 5 legacy Venue menu items in the "venue" workspace
    /// that were consolidated in Phase 2:
    /// venue-resource-builder, venue-resource-profiles, venue-sites, venue-setup, venue-availability.
    /// </summary>
    /// <param name="context">The Identity database context.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task representing the asynchronous retirement operation.</returns>
    public static async Task RetireLegacyVenueMenuItemsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct = default
    )
    {
        var legacySlugs = new[]
        {
            "venue-resource-builder",
            "venue-resource-profiles",
            "venue-sites",
            "venue-setup",
            "venue-availability",
        };

        var legacyItems = await context
            .MenuItems.IgnoreQueryFilters()
            .Where(m =>
                (legacySlugs.Contains(m.Slug) || legacySlugs.Contains(m.Slug.ToLower()))
                && !m.IsDeleted
            )
            .ToListAsync(ct);

        if (legacyItems.Count > 0)
        {
            foreach (var item in legacyItems)
            {
                item.IsDeleted = true;
                item.IsActive = false;
                item.DeletedAt = DateTime.UtcNow;
                item.ModifiedAt = DateTime.UtcNow;
            }

            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Venue menu reconciliation complete: retired {Count} legacy menu items.",
                legacyItems.Count
            );
        }
    }

    /// <summary>
    /// Safely retires legacy Venue menu items using a null logger when no logger is supplied.
    /// </summary>
    /// <param name="context">The Identity database context.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A task representing the asynchronous retirement operation.</returns>
    public static Task RetireLegacyVenueMenuItemsAsync(
        IdentityDbContext context,
        CancellationToken cancellationToken = default
    ) =>
        RetireLegacyVenueMenuItemsAsync(
            context,
            Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance,
            cancellationToken
        );

    /// <summary>
    /// Safely retires retired personal-account subscription/plan menu items in the admin workspace
    /// and clears any persisted role landing targets referencing their slugs.
    /// </summary>
    /// <param name="context">The Identity database context.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task representing the asynchronous retirement operation.</returns>
    public static Task RetireLegacyMyAccountMenuItemsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct = default
    ) => RetireSystemSlugsAsync(context, ["my-subscription", "my-plan"], "MyAccount", logger, ct);

    /// <summary>
    /// Safely retires removed legacy customization menu items (<c>menus</c>, <c>theme-management</c>,
    /// and <c>theme-gallery</c>) and clears any persisted role landing targets referencing their slugs
    /// (UX-DEC-07-C / UX-DEC-09).
    /// </summary>
    /// <param name="context">The Identity database context.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task representing the asynchronous retirement operation.</returns>
    public static Task RetireLegacyCustomizationMenuItemsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct = default
    ) =>
        RetireSystemSlugsAsync(
            context,
            ["menus", "theme-management", "theme-gallery"],
            "Customization",
            logger,
            ct
        );

    /// <summary>
    /// Safely retires the deferred Media Library placeholder menu items (<c>media</c> and
    /// <c>media-group</c>) and clears any persisted role landing targets referencing their slugs
    /// while preserving backend media upload/download services under <c>Media.Enabled</c>
    /// (SCRIPE-832 / UX-DEC-09).
    /// </summary>
    /// <param name="context">The Identity database context.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task representing the asynchronous retirement operation.</returns>
    public static Task RetireLegacyMediaPlaceholderMenuItemsAsync(
        IdentityDbContext context,
        ILogger logger,
        CancellationToken ct = default
    ) => RetireSystemSlugsAsync(context, ["media", "media-group"], "Media placeholder", logger, ct);

    private static async Task RetireSystemSlugsAsync(
        IdentityDbContext context,
        string[] retiredSlugs,
        string label,
        ILogger logger,
        CancellationToken ct
    )
    {
        var legacyItems = await context
            .MenuItems.IgnoreQueryFilters()
            .Where(m =>
                m.IsSystem
                && !m.IsDeleted
                && (retiredSlugs.Contains(m.Slug) || retiredSlugs.Contains(m.Slug.ToLower()))
            )
            .ToListAsync(ct);

        if (legacyItems.Count > 0)
        {
            var now = DateTime.UtcNow;
            foreach (var item in legacyItems)
            {
                item.IsDeleted = true;
                item.IsActive = false;
                item.DeletedAt = now;
                item.ModifiedAt = now;
            }

            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "{Label} menu reconciliation complete: retired {Count} legacy menu items.",
                label,
                legacyItems.Count
            );
        }

        foreach (var slug in retiredSlugs)
        {
            await MigrateRetiredLandingTargetsAsync(context, slug, null, logger, ct);
        }
    }
}
