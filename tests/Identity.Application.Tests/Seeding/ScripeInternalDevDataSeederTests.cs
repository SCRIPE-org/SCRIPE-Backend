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

            await setupCtx.Admins.AddAsync(
                new Admin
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
            .Admins.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstAsync(a => a.Id == tenantCopyAdminId);
        tenantLookalike.PasswordHash.Should().Be("preserve-tenant-hash");
        tenantLookalike.IsSuperAdmin.Should().BeFalse();
        tenantLookalike.IsProtected.Should().BeFalse();
        tenantLookalike.MustChangePassword.Should().BeTrue();

        var platformSuper = await verifyCtx
            .Admins.IgnoreQueryFilters()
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
                    .Admins.IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstAsync(a => a.TenantId == null && a.Username == "superadmin");
                var prodScripeTenant = await prodCtx
                    .Tenants.IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);
                var prodScripe = await prodCtx
                    .Admins.IgnoreQueryFilters()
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
                .Admins.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(a => a.TenantId == null && a.Username == "superadmin");
            var devScripeTenant = await verifyCtx
                .Tenants.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);
            var devScripe = await verifyCtx
                .Admins.IgnoreQueryFilters()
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
            .Admins.IgnoreQueryFilters()
            .Where(a => a.TenantId == scripeId && !a.IsDeleted)
            .ToListAsync();
        scripeAdmins.Should().HaveCount(4);
        scripeAdmins
            .Select(a => a.Username)
            .Should()
            .BeEquivalentTo([
                InternalTenantConstants.ScripeTenantAdminUsername,
                "scripe_crm_manager",
                "scripe_crm_rep",
                "scripe_venue_ops",
            ]);
        scripeAdmins
            .Should()
            .OnlyContain(a => !a.MustChangePassword && a.IsActive && a.IsAccountActivated);

        var scripeRoles = await verifyCtx
            .Roles.IgnoreQueryFilters()
            .Where(r => r.TenantId == scripeId && !r.IsDeleted)
            .ToListAsync();
        scripeRoles.Should().HaveCount(4);
        scripeRoles
            .Select(r => r.Code)
            .Should()
            .BeEquivalentTo([
                InternalTenantConstants.ScripeTenantSuperAdminRoleCode,
                "T_SCRIPE_CRM_MANAGER",
                "T_SCRIPE_CRM_SALES_REP",
                "T_SCRIPE_VENUE_OPS",
            ]);

        var scripeTenantPermIds = await verifyCtx
            .TenantPermissions.IgnoreQueryFilters()
            .Where(tp => tp.TenantId == scripeId && !tp.IsDeleted)
            .Select(tp => tp.PermissionId)
            .ToListAsync();
        scripeTenantPermIds.Should().Contain(crmPermId);
        scripeTenantPermIds.Should().Contain(venuePermId);
        scripeTenantPermIds.Should().NotContain(platformPermId);

        var scripeRoleIds = scripeRoles.Select(r => r.Id).ToList();
        var scripeRolePermIds = await verifyCtx
            .RolePermissions.IgnoreQueryFilters()
            .Where(rp => scripeRoleIds.Contains(rp.RoleId) && !rp.IsDeleted)
            .Select(rp => rp.PermissionId)
            .ToListAsync();
        scripeRolePermIds.Should().NotContain(platformPermId);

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
