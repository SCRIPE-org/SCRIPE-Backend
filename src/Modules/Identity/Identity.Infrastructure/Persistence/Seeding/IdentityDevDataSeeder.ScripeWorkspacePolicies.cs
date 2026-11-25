using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Per-workspace start-page policy seeding for <c>SCRIPE</c> internal tenant roles whose
/// landing targets specific menu leaves (<c>menu:&lt;slug&gt;</c>).
/// </summary>
public partial class IdentityDevDataSeeder
{
    private sealed record ScripeWorkspaceEntrySpec(
        string RoleCode,
        string WorkspaceKey,
        string MenuSlug,
        bool IsEnforced
    );

    private static readonly IReadOnlyList<ScripeWorkspaceEntrySpec> ScripeWorkspaceEntrySpecs =
    [
        new("T_SCRIPE_DATA_INT", "admin", "data-transfer-entities", false),
        new("T_SCRIPE_FIN_CTRL", "venue", "venue-money", true),
        new("T_SCRIPE_FIN_ACCT", "venue", "venue-payments", true),
        new("T_SCRIPE_CRM_SDR", "crm", "crm-leads", true),
        new("T_SCRIPE_AUDITOR", "admin", "audit", true),
    ];

    private static async Task SeedScripeInternalWorkspaceEntryPoliciesAsync(
        IdentityDbContext context,
        IReadOnlyDictionary<string, Role> rolesByCode,
        ILogger logger,
        CancellationToken ct
    )
    {
        var workspaceKeys = ScripeWorkspaceEntrySpecs
            .Select(s => s.WorkspaceKey)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var workspaces = await context
            .Workspaces.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(w => !w.IsDeleted && workspaceKeys.Contains(w.Key))
            .ToDictionaryAsync(w => w.Key, StringComparer.OrdinalIgnoreCase, ct);

        if (workspaces.Count == 0)
            return;

        var menuSlugs = ScripeWorkspaceEntrySpecs
            .Select(s => s.MenuSlug)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var menuItems = await context
            .MenuItems.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m => !m.IsDeleted && menuSlugs.Contains(m.Slug))
            .ToDictionaryAsync(m => m.Slug, StringComparer.OrdinalIgnoreCase, ct);

        if (menuItems.Count == 0)
            return;

        var targetRoleIds = ScripeWorkspaceEntrySpecs
            .Where(s => rolesByCode.ContainsKey(s.RoleCode))
            .Select(s => rolesByCode[s.RoleCode].Id)
            .Distinct()
            .ToList();

        var existingPolicies = await context
            .RoleWorkspaceEntryPolicies.IgnoreQueryFilters()
            .Where(p => targetRoleIds.Contains(p.RoleId))
            .ToListAsync(ct);

        var policyByKey = existingPolicies.ToDictionary(p => (p.RoleId, p.WorkspaceId));
        var changes = 0;

        foreach (var spec in ScripeWorkspaceEntrySpecs)
        {
            if (
                !rolesByCode.TryGetValue(spec.RoleCode, out var role)
                || !workspaces.TryGetValue(spec.WorkspaceKey, out var workspace)
                || !menuItems.TryGetValue(spec.MenuSlug, out var menuItem)
            )
            {
                continue;
            }

            if (!policyByKey.TryGetValue((role.Id, workspace.Id), out var existing))
            {
                var created = RoleWorkspaceEntryPolicy.Create(
                    role.Id,
                    workspace.Id,
                    menuItem.Id,
                    spec.IsEnforced
                );
                await context.RoleWorkspaceEntryPolicies.AddAsync(created, ct);
                policyByKey[(role.Id, workspace.Id)] = created;
                changes++;
            }
            else if (existing.IsDeleted)
            {
                existing.Reactivate(menuItem.Id, spec.IsEnforced);
                changes++;
            }
            else if (existing.MenuItemId != menuItem.Id || existing.IsEnforced != spec.IsEnforced)
            {
                existing.Update(menuItem.Id, spec.IsEnforced);
                changes++;
            }
        }

        if (changes > 0)
        {
            await context.SaveChangesAsync(ct);
            context.ChangeTracker.Clear();
            logger.LogInformation(
                "Synchronized {Count} workspace-entry policy rows for SCRIPE internal roles",
                changes
            );
        }
    }
}
