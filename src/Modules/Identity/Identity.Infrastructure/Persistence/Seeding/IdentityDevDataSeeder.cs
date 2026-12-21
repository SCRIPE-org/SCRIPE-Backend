using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using Identity.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenIddict.Abstractions;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Modular development data seeder for Identity.
/// Seeds realistic platform admins, roles, user groups, and multi-tenant structures
/// with both activated and pending-activation accounts.
/// </summary>
public partial class IdentityDevDataSeeder : IModuleDevDataSeeder
{
    /// <summary>
    /// Gets the owning module name for this development data seeder.
    /// </summary>
    public string ModuleName => "Identity";

    /// <summary>
    /// Gets the execution order for this module development seeder.
    /// </summary>
    public int Order => 10;

    /// <summary>
    /// Seeds deterministic multi-tenant Identity development and UAT records.
    /// </summary>
    /// <param name="serviceProvider">The root service provider used to resolve scoped dependencies.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>A task representing the asynchronous development seeding operation.</returns>
    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("IdentityDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var hashedPassword = passwordHasher.Hash(DevSeedConstants.DefaultPassword);

        // ── 1. Platform Super Admins ──────────────────────────────────────────
        await SeedPlatformAdminsAsync(context, hashedPassword, logger, ct);

        // ── 2. Tenants Hierarchy ──────────────────────────────────────────────
        await SeedTenantsAsync(context, logger, ct);

        // ── 3. Tenant Content (Roles, Admins, Assignments, Groups) ───────────
        await SeedTenantContentAsync(context, hashedPassword, logger, ct);

        // ── 3b. SCRIPE Internal Dogfooding Team, Roles & Permissions ──────────
        await SeedScripeInternalDogfoodingAsync(context, hashedPassword, logger, ct);

        // ── 4. End Users (Portal Athletes, Coaches, Parents) ──────────────────
        await SeedCustomerAccountsAsync(context, hashedPassword, logger, ct);

        // ── 5. System Audit Logs ──────────────────────────────────────────────
        await SeedAuditLogsAsync(context, logger, ct);

        // ── 6. Identity Providers (OIDC / OAuth2 SSO) ─────────────────────────
        await SeedIdentityProvidersAsync(
            context,
            scope.ServiceProvider.GetRequiredService<IIdEncryptionService>(),
            logger,
            ct
        );

        // ── 7. OAuth Applications (Mobile App & Client Portals) ───────────────
        await SeedOAuthApplicationsAsync(
            context,
            scope.ServiceProvider.GetService<IOpenIddictApplicationManager>(),
            logger,
            ct
        );

        // ── 8. Sovereign Account World v3.0 Bounded Entities ─────────────────
        await SeedSovereignAccountWorldDataAsync(context, logger, ct);

        // ── 9. Development OperationalScopeGrants (TenantContext Drill-Down) ──
        await SeedOperationalScopeGrantsAsync(context, logger, ct);

        logger.LogInformation("Identity dev test data seeding completed successfully ✅");
    }
}
