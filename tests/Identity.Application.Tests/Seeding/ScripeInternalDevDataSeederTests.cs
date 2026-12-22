using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Architecture;
using Identity.Application.Abstractions;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Seeding;

/// <summary>
/// Verifies development seeding for the SCRIPE internal tenant, scoped platform admin lookup,
/// development password rotation unlock, and idempotent internal team provisioning.
/// </summary>
[Collection("SeedingEnvironment")]
public sealed class ScripeInternalDevDataSeederTests
{
    private sealed class SimpleTestPasswordHasher : IPasswordHasher
    {
        public string Hash(string password) => $"HASHED::{password}";

        public bool Verify(string password, string hash) => hash == Hash(password);
    }

    /// <summary>
    /// Ensures <see cref="DevSeedConstants.AllTenantIds"/> remains strictly limited to the six
    /// commercial development clubs while deriving distinct SCRIPE demo IDs from a runtime tenant UUID.
    /// </summary>
    [Fact]
    public void DevSeedConstants_AllTenantIds_PreservesCommercialSixClubCountAndExcludesScripe()
    {
        var runtimeScripeId = Guid.NewGuid();
        DevSeedConstants.AllTenantIds.Should().HaveCount(6);
        DevSeedConstants.AllTenantIds.Should().NotContain(runtimeScripeId);

        Guid[] distinctIds =
        [
            DevSeedConstants.GetScripeDemoSiteId(runtimeScripeId),
            DevSeedConstants.GetScripeDemoArenaFacilityId(runtimeScripeId),
            DevSeedConstants.GetScripeDemoPitchResourceId(runtimeScripeId),
            DevSeedConstants.GetScripeDemoPadelResourceId(runtimeScripeId),
            DevSeedConstants.GetScripeCrmManagerAdminId(runtimeScripeId),
            DevSeedConstants.GetScripeCrmSalesRepAdminId(runtimeScripeId),
            DevSeedConstants.GetScripeVenueOpsAdminId(runtimeScripeId),
        ];

        distinctIds.Should().OnlyContain(id => id != Guid.Empty && id != runtimeScripeId);
        distinctIds.Distinct().Should().HaveCount(distinctIds.Length);
    }

    /// <summary>
    /// Verifies that <see cref="IdentityDevDataSeeder"/> scopes platform super-admin matching
    /// strictly to <c>TenantId == null</c> so tenant-scoped admins never collide with Platform Root.
    /// </summary>
    /// <returns>A task representing the asynchronous verification test.</returns>
    [Fact]
    public async Task SeedDevAsync_WhenTenantAdminSharesPlatformEmail_ScopesLookupToPlatformRoot()
    {
        var dbName = $"ScripeDevScope_{Guid.NewGuid():N}";
        var tenantCopyAdminId = Guid.NewGuid();

        await using (var setupCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName))
        {
            await setupCtx.Tenants.AddAsync(
                new Tenant
                {
                    Id = DevSeedConstants.AhlyTenantId,
                    Code = "AHLY",
                    Name = "Al-Ahly Sports Academy",
                    Kind = TenantKind.Customer,
                    IsActive = true,
                    HierarchyLevel = 0,
                    HierarchyPath = $"/{DevSeedConstants.AhlyTenantId}/",
                    CreatedAt = DateTime.UtcNow,
                }
            );

            await setupCtx.Users.AddAsync(
                new global::Identity.Domain.Entities.User
                {
                    Id = tenantCopyAdminId,
                    TenantId = DevSeedConstants.AhlyTenantId,
                    Username = "ahly_platform_lookalike",
                    Email = InternalTenantConstants.PlatformSuperAdminEmail,
                    FirstName = "Lookalike",
                    LastName = "TenantAdmin",
                    PasswordHash = "preserve-tenant-hash",
                    IsSuperAdmin = false,
                    IsProtected = false,
                    IsActive = true,
                    IsAccountActivated = true,
                    MustChangePassword = true,
                    CreatedAt = DateTime.UtcNow,
                }
            );

            await setupCtx.SaveChangesAsync();
        }

        var services = BuildDevSeederServiceProvider(dbName, out var hasher);
        await using (services)
        {
            var seeder = new IdentityDevDataSeeder();
            await seeder.SeedDevAsync(services);
        }

        await using var verifyCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName);

        var tenantLookalike = await verifyCtx
            .Users.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstAsync(a => a.Id == tenantCopyAdminId);
        tenantLookalike.PasswordHash.Should().Be("preserve-tenant-hash");
        tenantLookalike.IsSuperAdmin.Should().BeFalse();
        tenantLookalike.IsProtected.Should().BeFalse();
        tenantLookalike.MustChangePassword.Should().BeTrue();

        var platformSuper = await verifyCtx
            .Users.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.TenantId == null && a.Username == "superadmin");
        platformSuper.Should().NotBeNull();
        platformSuper!.PasswordHash.Should().Be(hasher.Hash(DevSeedConstants.DefaultPassword));
        platformSuper.MustChangePassword.Should().BeFalse();
        platformSuper.IsProtected.Should().BeTrue();
        platformSuper.IsSuperAdmin.Should().BeTrue();
    }

    /// <summary>
    /// Verifies that production bootstrap preserves <c>MustChangePassword = true</c>, whereas
    /// development data seeding clears <c>MustChangePassword = false</c> and resets deterministic
    /// development passwords for both <c>superadmin</c> and <c>scripeadmin</c>.
    /// </summary>
    /// <returns>A task representing the asynchronous password unlock verification.</returns>
    [Fact]
    public async Task SeedDevAsync_UnlocksMustChangePasswordForSuperAdminAndScripeAdmin_WhileProductionRemainsLocked()
    {
        var priorSuperPass = Environment.GetEnvironmentVariable(
            "SCRIPE_SUPERADMIN_INITIAL_PASSWORD"
        );
        var priorTenantPass = Environment.GetEnvironmentVariable(
            "SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD"
        );
        var priorTenantEmail = Environment.GetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL");

        try
        {
            Environment.SetEnvironmentVariable("SCRIPE_SUPERADMIN_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD", null);
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", null);

            var dbName = $"ScripeDevUnlock_{Guid.NewGuid():N}";
            var prodConfig = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ASPNETCORE_ENVIRONMENT"] = "Production",
                        ["SeedDatabase:SuperAdminInitialPassword"] = "ProdRoot!Secret2026#",
                        ["SeedDatabase:ScripeTenantAdminInitialPassword"] =
                            "ProdScripe!Secret2026#",
                    }
                )
                .Build();

            var hasher = new SimpleTestPasswordHasher();
            await using (var prodCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName))
            {
                await ScripeInternalTenantSeeder.SyncAsync(
                    prodCtx,
                    hasher,
                    prodConfig,
                    null,
                    NullLogger.Instance
                );
                await RoleAndAdminSeeder.SyncAsync(
                    prodCtx,
                    hasher,
                    [],
                    NullLogger.Instance,
                    CancellationToken.None,
                    permissionProviders: null,
                    configuration: prodConfig
                );

                var prodSuper = await prodCtx
                    .Users.IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstAsync(a => a.TenantId == null && a.Username == "superadmin");
                var prodScripeTenant = await prodCtx
                    .Tenants.IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);
                var prodScripe = await prodCtx
                    .Users.IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstAsync(a =>
                        a.TenantId == prodScripeTenant.Id
                        && a.Username == InternalTenantConstants.ScripeTenantAdminUsername
                    );

                prodSuper.MustChangePassword.Should().BeTrue();
                prodScripe.MustChangePassword.Should().BeTrue();
            }

            var services = BuildDevSeederServiceProvider(dbName, out _, hasher);
            await using (services)
            {
                var seeder = new IdentityDevDataSeeder();
                await seeder.SeedDevAsync(services);
                await seeder.SeedDevAsync(services);
            }

            await using var verifyCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName);
            var devSuper = await verifyCtx
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(a => a.TenantId == null && a.Username == "superadmin");
            var devScripeTenant = await verifyCtx
                .Tenants.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);
            var devScripe = await verifyCtx
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(a =>
                    a.TenantId == devScripeTenant.Id
                    && a.Username == InternalTenantConstants.ScripeTenantAdminUsername
                );

            devSuper.MustChangePassword.Should().BeFalse();
            devSuper.PasswordHash.Should().Be(hasher.Hash(DevSeedConstants.DefaultPassword));
            devScripe.MustChangePassword.Should().BeFalse();
            devScripe.PasswordHash.Should().Be(hasher.Hash(DevSeedConstants.DefaultPassword));
            devScripe.IsProtected.Should().BeTrue();
            devScripe.IsLastSuperAdminInTenant.Should().BeTrue();
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                "SCRIPE_SUPERADMIN_INITIAL_PASSWORD",
                priorSuperPass
            );
            Environment.SetEnvironmentVariable(
                "SCRIPE_TENANT_ADMIN_INITIAL_PASSWORD",
                priorTenantPass
            );
            Environment.SetEnvironmentVariable("SCRIPE_TENANT_ADMIN_EMAIL", priorTenantEmail);
        }
    }

    /// <summary>
    /// Verifies that <see cref="IdentityDevDataSeeder"/> seeds SCRIPE internal roles, staff
    /// admins, user groups, and non-platform tenant permissions idempotently on repeated runs.
    /// </summary>
    /// <returns>A task representing the asynchronous idempotency and permission verification.</returns>
    [Fact]
    public async Task SeedDevAsync_SeedsScripeInternalStaffAndRolesIdempotently_ExcludingPlatformOnlyPermissions()
    {
        var dbName = $"ScripeDevIdempotent_{Guid.NewGuid():N}";
        var crmPermId = Guid.NewGuid();
        var venuePermId = Guid.NewGuid();
        var platformPermId = Guid.NewGuid();
        var pluginsPermId = Guid.NewGuid();
        var marketplacePermId = Guid.NewGuid();

        await using (var setupCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName))
        {
            await setupCtx.Permissions.AddRangeAsync(
                new Permission
                {
                    Id = crmPermId,
                    Resource = "crm.opportunities",
                    Action = "view",
                    RequiredModule = "CRM",
                    PlatformOnly = false,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                new Permission
                {
                    Id = venuePermId,
                    Resource = "reservations",
                    Action = "view",
                    RequiredModule = "Venue",
                    PlatformOnly = false,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                new Permission
                {
                    Id = platformPermId,
                    Resource = "editions",
                    Action = "manage",
                    RequiredModule = "Entitlements",
                    PlatformOnly = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                new Permission
                {
                    Id = pluginsPermId,
                    Resource = "plugins_catalog",
                    Action = "view",
                    RequiredModule = "Plugins",
                    PlatformOnly = false,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                },
                new Permission
                {
                    Id = marketplacePermId,
                    Resource = "applistings",
                    Action = "view",
                    RequiredModule = "Marketplace",
                    PlatformOnly = false,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                }
            );
            await setupCtx.SaveChangesAsync();
        }

        var services = BuildDevSeederServiceProvider(dbName, out _);
        await using (services)
        {
            var seeder = new IdentityDevDataSeeder();
            await seeder.SeedDevAsync(services);
            await seeder.SeedDevAsync(services);
        }

        await using var verifyCtx = IdentityTestDbContextFactory.Create(tenantId: null, dbName);

        var scripeTenant = await verifyCtx
            .Tenants.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);
        scripeTenant.Should().NotBeNull();
        scripeTenant!.Kind.Should().Be(TenantKind.Internal);
        scripeTenant.Code.Should().Be(InternalTenantConstants.ScripeTenantCode);

        var scripeId = scripeTenant.Id;
        scripeId.Should().NotBe(Guid.Empty);

        var scripeAdmins = await verifyCtx
            .Users.IgnoreQueryFilters()
            .Where(a => a.TenantId == scripeId && !a.IsDeleted)
            .ToListAsync();
        scripeAdmins.Should().HaveCount(21);
        scripeAdmins
            .Select(a => a.Username)
            .OrderBy(x => x, StringComparer.Ordinal)
            .Should()
            .BeEquivalentTo(
                new[]
                {
                    InternalTenantConstants.ScripeTenantAdminUsername,
                    "scripe_exec_lead",
                    "scripe_it_security",
                    "scripe_dpo",
                    "scripe_data_lead",
                    "scripe_crm_manager",
                    "scripe_fin_controller",
                    "scripe_hr_manager",
                    "scripe_venue_ops",
                    "scripe_crm_rep",
                    "scripe_fin_accountant",
                    "scripe_hr_coordinator",
                    "scripe_venue_coord",
                    "scripe_crm_sdr",
                    "scripe_auditor",
                    "scripe_employee",
                    "scripe_mr_crm_hr",
                    "scripe_mr_crm_fin",
                    "scripe_mr_mgr_emp",
                    "scripe_mr_rep_mgr",
                    "scripe_mr_pii_masked",
                }
                    .OrderBy(x => x, StringComparer.Ordinal)
                    .ToArray()
            );
        scripeAdmins
            .Should()
            .OnlyContain(a => !a.MustChangePassword && a.IsActive && a.IsAccountActivated);

        var scripeRoles = await verifyCtx
            .Roles.IgnoreQueryFilters()
            .Where(r => r.TenantId == scripeId && !r.IsDeleted)
            .ToListAsync();
        scripeRoles.Should().HaveCount(16);
        scripeRoles
            .Select(r => r.Code)
            .OrderBy(x => x, StringComparer.Ordinal)
            .Should()
            .BeEquivalentTo(
                new[]
                {
                    InternalTenantConstants.ScripeTenantSuperAdminRoleCode,
                    "T_SCRIPE_EXEC_LEAD",
                    "T_SCRIPE_IT_SEC",
                    "T_SCRIPE_COMPLIANCE_DPO",
                    "T_SCRIPE_DATA_INT",
                    "T_SCRIPE_CRM_MANAGER",
                    "T_SCRIPE_FIN_CTRL",
                    "T_SCRIPE_HR_MGR",
                    "T_SCRIPE_VENUE_OPS",
                    "T_SCRIPE_CRM_SALES_REP",
                    "T_SCRIPE_FIN_ACCT",
                    "T_SCRIPE_HR_COORD",
                    "T_SCRIPE_VENUE_COORD",
                    "T_SCRIPE_CRM_SDR",
                    "T_SCRIPE_AUDITOR",
                    "T_SCRIPE_EMPLOYEE",
                }
                    .OrderBy(x => x, StringComparer.Ordinal)
                    .ToArray()
            );

        var saRole = scripeRoles.Single(r =>
            r.Code == InternalTenantConstants.ScripeTenantSuperAdminRoleCode
        );
        saRole.IsPermissionLocked.Should().BeTrue();
        saRole.Priority.Should().Be(0);
        saRole.DefaultLandingTarget.Should().Be("overview");

        var empRole = scripeRoles.Single(r => r.Code == "T_SCRIPE_EMPLOYEE");
        empRole.IsSystem.Should().BeTrue();
        empRole.IsDefaultRole.Should().BeTrue();
        empRole.Priority.Should().Be(900);

        var scripeGroups = await verifyCtx
            .UserGroups.IgnoreQueryFilters()
            .Where(g => g.TenantId == scripeId && !g.IsDeleted)
            .ToListAsync();
        scripeGroups.Should().HaveCount(10);

        var piiGroup = scripeGroups.Single(g => g.Code == "GRP_SCRIPE_PII_MASKED");
        var piiRestrictions = await verifyCtx
            .UserGroupRestrictions.IgnoreQueryFilters()
            .Where(r => r.UserGroupId == piiGroup.Id && !r.IsDeleted)
            .ToListAsync();
        piiRestrictions.Should().HaveCount(5);

        var scripeTenantPermIds = await verifyCtx
            .TenantPermissions.IgnoreQueryFilters()
            .Where(tp => tp.TenantId == scripeId && !tp.IsDeleted)
            .Select(tp => tp.PermissionId)
            .ToListAsync();
        scripeTenantPermIds.Should().Contain(crmPermId);
        scripeTenantPermIds.Should().Contain(venuePermId);
        scripeTenantPermIds.Should().NotContain(platformPermId);
        scripeTenantPermIds.Should().NotContain(pluginsPermId);
        scripeTenantPermIds.Should().NotContain(marketplacePermId);

        var scripeRoleIds = scripeRoles.Select(r => r.Id).ToList();
        var scripeRolePermIds = await verifyCtx
            .RolePermissions.IgnoreQueryFilters()
            .Where(rp => scripeRoleIds.Contains(rp.RoleId) && !rp.IsDeleted)
            .Select(rp => rp.PermissionId)
            .ToListAsync();
        scripeRolePermIds.Should().NotContain(platformPermId);
        scripeRolePermIds.Should().NotContain(pluginsPermId);
        scripeRolePermIds.Should().NotContain(marketplacePermId);

        var scripeGrants = await verifyCtx
            .OperationalScopeGrants.IgnoreQueryFilters()
            .Where(g => g.TenantId == scripeId)
            .ToListAsync();
        scripeGrants.Should().BeEmpty();
    }

    private static ServiceProvider BuildDevSeederServiceProvider(
        string dbName,
        out IPasswordHasher hasher,
        IPasswordHasher? explicitHasher = null
    )
    {
        hasher = explicitHasher ?? new SimpleTestPasswordHasher();

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.EncryptString(Arg.Any<string>()).Returns(ci => $"enc:{ci.Arg<string>()}");

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => IdentityTestDbContextFactory.Create(tenantId: null, dbName));
        services.AddSingleton(hasher);
        services.AddSingleton(idEncryption);
        return services.BuildServiceProvider();
    }
}
