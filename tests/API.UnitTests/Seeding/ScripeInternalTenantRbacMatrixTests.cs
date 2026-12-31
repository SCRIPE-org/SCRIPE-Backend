using System.Reflection;
using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Database;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace API.UnitTests.Seeding;

/// <summary>
/// Full-catalog live-provider acceptance tests for the sovereign <c>SCRIPE</c> internal tenant:
/// verifies compiled permission providers (<c>642</c> catalog -> <c>541</c> active pool),
/// exact 16-role permission counts/scopes/FLS/SoD invariants, 10 UserGroups,
/// <c>GRP_SCRIPE_PII_MASKED</c> dotted-resource overlays, workspace entry policies,
/// <c>MR-01..MR-05</c> multi-role resolution, and repeat-seed idempotency.
/// </summary>
public sealed class ScripeInternalTenantRbacMatrixTests
{
    private static readonly IReadOnlyDictionary<string, int> ExpectedRolePermissionCounts =
        new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["T_SCRIPE_SA"] = 541,
            ["T_SCRIPE_EXEC_LEAD"] = 58,
            ["T_SCRIPE_IT_SEC"] = 134,
            ["T_SCRIPE_COMPLIANCE_DPO"] = 56,
            ["T_SCRIPE_DATA_INT"] = 121,
            ["T_SCRIPE_CRM_MANAGER"] = 93,
            ["T_SCRIPE_FIN_CTRL"] = 71,
            ["T_SCRIPE_HR_MGR"] = 83,
            ["T_SCRIPE_VENUE_OPS"] = 89,
            ["T_SCRIPE_CRM_SALES_REP"] = 51,
            ["T_SCRIPE_FIN_ACCT"] = 25,
            ["T_SCRIPE_HR_COORD"] = 41,
            ["T_SCRIPE_VENUE_COORD"] = 40,
            ["T_SCRIPE_CRM_SDR"] = 38,
            ["T_SCRIPE_AUDITOR"] = 113,
            ["T_SCRIPE_EMPLOYEE"] = 15,
        };

    private static readonly IReadOnlyDictionary<
        string,
        (int Priority, string Landing, bool Enforced)
    > ExpectedRoleLanding = new Dictionary<string, (int, string, bool)>(StringComparer.Ordinal)
    {
        ["T_SCRIPE_SA"] = (0, "overview", false),
        ["T_SCRIPE_EXEC_LEAD"] = (10, "hub", false),
        ["T_SCRIPE_IT_SEC"] = (20, "workspace:user", true),
        ["T_SCRIPE_COMPLIANCE_DPO"] = (30, "workspace:compliance", true),
        ["T_SCRIPE_DATA_INT"] = (35, "menu:data-transfer-entities", false),
        ["T_SCRIPE_CRM_MANAGER"] = (40, "workspace:crm", true),
        ["T_SCRIPE_FIN_CTRL"] = (42, "menu:venue-money", true),
        ["T_SCRIPE_HR_MGR"] = (45, "workspace:hrms", true),
        ["T_SCRIPE_VENUE_OPS"] = (50, "workspace:venue", true),
        ["T_SCRIPE_CRM_SALES_REP"] = (60, "workspace:crm", true),
        ["T_SCRIPE_FIN_ACCT"] = (65, "menu:venue-payments", true),
        ["T_SCRIPE_HR_COORD"] = (75, "workspace:hrms", true),
        ["T_SCRIPE_VENUE_COORD"] = (78, "workspace:venue", true),
        ["T_SCRIPE_CRM_SDR"] = (80, "menu:crm-leads", true),
        ["T_SCRIPE_AUDITOR"] = (85, "menu:audit", true),
        ["T_SCRIPE_EMPLOYEE"] = (900, "hub", false),
    };

    [Fact]
    public async Task LiveCatalogSeed_ProducesExact437Pool16Roles10Groups5Policies_AndIsIdempotentOnRestart()
    {
        var dbName = $"ScripeLiveMatrix_{Guid.NewGuid():N}";
        await using var sp = BuildSeedServiceProvider(dbName);
        var permProviders = DiscoverProviders<IModulePermissionProvider>();
        var menuProviders = DiscoverProviders<IModuleMenuProvider>();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["ASPNETCORE_ENVIRONMENT"] = "Development" }
            )
            .Build();
        var hasher = sp.GetRequiredService<IPasswordHasher>();

        List<Permission> catalogPerms;
        await using (var scope = sp.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            catalogPerms = await PermissionSeeder.SyncFromProvidersAsync(
                db,
                permProviders,
                NullLogger.Instance,
                CancellationToken.None
            );
            await ScripeInternalTenantSeeder.SyncAsync(
                db,
                hasher,
                config,
                null,
                NullLogger.Instance,
                CancellationToken.None
            );
            await RoleAndUserSeeder.SyncAsync(
                db,
                hasher,
                catalogPerms,
                NullLogger.Instance,
                CancellationToken.None,
                permProviders,
                config
            );
            await WorkspaceSeeder.SyncAsync(
                db,
                menuProviders,
                NullLogger.Instance,
                CancellationToken.None
            );
            await MenuItemSeeder.SyncFromProvidersAsync(
                db,
                menuProviders,
                NullLogger.Instance,
                CancellationToken.None
            );
        }

        catalogPerms.Should().HaveCount(642);
        catalogPerms.Count(p => p.PlatformOnly).Should().Be(71);

        var devSeeder = new IdentityDevDataSeeder();
        await devSeeder.SeedDevAsync(sp);

        // Simulate restart: RoleAndUserSeeder -> IdentityDevDataSeeder repeat execution
        await using (var restartScope = sp.CreateAsyncScope())
        {
            var db = restartScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            await ScripeInternalTenantSeeder.SyncAsync(
                db,
                hasher,
                config,
                null,
                NullLogger.Instance,
                CancellationToken.None
            );
            await RoleAndUserSeeder.SyncAsync(
                db,
                hasher,
                catalogPerms,
                NullLogger.Instance,
                CancellationToken.None,
                permProviders,
                config
            );
        }
        await devSeeder.SeedDevAsync(sp);

        await using var verifyScope = sp.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var scripeTenant = await verifyDb
            .Tenants.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);
        scripeTenant.Kind.Should().Be(TenantKind.Internal);
        scripeTenant.EditionName.Should().Be(InternalTenantConstants.ScripeInternalEditionName);

        var tenantPerms = await verifyDb
            .TenantPermissions.IgnoreQueryFilters()
            .Include(tp => tp.Permission)
            .Where(tp => tp.TenantId == scripeTenant.Id && !tp.IsDeleted && tp.IsActive)
            .ToListAsync();
        tenantPerms.Should().HaveCount(541);
        tenantPerms
            .Should()
            .OnlyContain(tp =>
                !tp.Permission.PlatformOnly
                && tp.Permission.RequiredModule != "Plugins"
                && tp.Permission.RequiredModule != "Marketplace"
            );

        var roles = await verifyDb
            .Roles.IgnoreQueryFilters()
            .Where(r => r.TenantId == scripeTenant.Id && !r.IsDeleted)
            .ToListAsync();
        roles.Should().HaveCount(16);

        var roleIds = roles.Select(r => r.Id).ToList();
        var allRolePerms = await verifyDb
            .RolePermissions.IgnoreQueryFilters()
            .Include(rp => rp.Permission)
            .Where(rp => roleIds.Contains(rp.RoleId) && !rp.IsDeleted && rp.IsActive)
            .ToListAsync();

        allRolePerms.Should().OnlyContain(rp => rp.ScopeOverride != "all_tenants");
        allRolePerms
            .Should()
            .OnlyContain(rp =>
                !rp.Permission.PlatformOnly
                && rp.Permission.RequiredModule != "Plugins"
                && rp.Permission.RequiredModule != "Marketplace"
            );

        foreach (var role in roles)
        {
            var rps = allRolePerms.Where(rp => rp.RoleId == role.Id).ToList();
            rps.Should()
                .HaveCount(
                    ExpectedRolePermissionCounts[role.Code],
                    $"role {role.Code} must match workbook count"
                );
            var (prio, landing, enforced) = ExpectedRoleLanding[role.Code];
            role.Priority.Should().Be(prio);
            role.DefaultLandingTarget.Should().Be(landing);
            role.IsLandingEnforced.Should().Be(enforced);
        }

        // SoD invariants (SOD-01..SOD-07)
        var roleByCode = roles.ToDictionary(r => r.Code);
        IReadOnlySet<string> CodesFor(string code) =>
            allRolePerms
                .Where(rp => rp.RoleId == roleByCode[code].Id)
                .Select(rp => rp.Permission.PermissionCode)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var auditorCodes = CodesFor("T_SCRIPE_AUDITOR");
        var mutating = auditorCodes
            .Where(c =>
                c.Contains(".create", StringComparison.OrdinalIgnoreCase)
                || c.Contains(".delete", StringComparison.OrdinalIgnoreCase)
                || c.Contains(".export", StringComparison.OrdinalIgnoreCase)
                || c.Contains(".import", StringComparison.OrdinalIgnoreCase)
                || c.Contains(".approve", StringComparison.OrdinalIgnoreCase)
                || c.Contains(".execute", StringComparison.OrdinalIgnoreCase)
                || c.Contains(".impersonate", StringComparison.OrdinalIgnoreCase)
                || (
                    c.Contains(".update", StringComparison.OrdinalIgnoreCase)
                    && !c.Equals("profile.update", StringComparison.OrdinalIgnoreCase)
                )
            )
            .ToList();
        mutating.Should().BeEmpty("T_SCRIPE_AUDITOR must have zero non-self-service mutations");

        var finAcct = CodesFor("T_SCRIPE_FIN_ACCT");
        finAcct.Should().NotContain("finance.refunds.approve");
        finAcct.Should().NotContain("catalog-pricing.override-price.manage");
        CodesFor("T_SCRIPE_FIN_CTRL").Should().Contain("finance.refunds.approve");

        var itSec = CodesFor("T_SCRIPE_IT_SEC");
        itSec.Should().NotContain("tenants.cascade_delete");
        itSec.Should().NotContain("tenants.delete");
        itSec.Should().NotContain("tenants.create");
        itSec.Should().NotContain("users.impersonate");
        itSec.Should().NotContain("audit.export");

        var venueCoord = CodesFor("T_SCRIPE_VENUE_COORD");
        venueCoord.Should().NotContain("venue.scope.override");
        venueCoord.Should().NotContain("facilities.create");
        venueCoord.Should().NotContain("facilities.update");
        venueCoord.Should().NotContain("facilities.delete");

        var salesRep = CodesFor("T_SCRIPE_CRM_SALES_REP");
        salesRep.Should().NotContain("crm.opportunities.stage.override");
        salesRep.Should().NotContain("crm.opportunities.reopen");
        salesRep.Should().NotContain("crm.pipelines.manage");
        salesRep.Should().NotContain("crm.settings.manage");
        salesRep.Should().NotContain("crm.reports.export");

        // Newly added contracting HRMS permissions stay restricted to T_SCRIPE_SA (not leaked to read-only/baseline roles)
        CodesFor("T_SCRIPE_SA").Should().Contain(["daily-wages.approve", "end-of-service.approve"]);
        auditorCodes.Should().NotContain("daily-wages.approve");
        auditorCodes.Should().NotContain("end-of-service.approve");
        CodesFor("T_SCRIPE_EMPLOYEE").Should().NotContain("daily-wages.approve");
        CodesFor("T_SCRIPE_EMPLOYEE").Should().NotContain("end-of-service.approve");

        // Verify 10 UserGroups, UserGroupRole links, and 5 UserGroupRestriction rows on GRP_SCRIPE_PII_MASKED
        var groups = await verifyDb
            .UserGroups.IgnoreQueryFilters()
            .Where(g => g.TenantId == scripeTenant.Id && !g.IsDeleted)
            .ToListAsync();
        groups.Should().HaveCount(10);

        var piiGroup = groups.Single(g => g.Code == "GRP_SCRIPE_PII_MASKED");
        var piiRoles = await verifyDb
            .UserGroupRoles.IgnoreQueryFilters()
            .Where(ugr => ugr.UserGroupId == piiGroup.Id && !ugr.IsDeleted)
            .ToListAsync();
        piiRoles.Should().BeEmpty();

        var piiRestrictions = await verifyDb
            .UserGroupRestrictions.IgnoreQueryFilters()
            .Where(r => r.UserGroupId == piiGroup.Id && !r.IsDeleted)
            .ToListAsync();
        piiRestrictions
            .Select(r => r.PermissionCode)
            .OrderBy(x => x, StringComparer.Ordinal)
            .Should()
            .BeEquivalentTo(
                new[]
                {
                    "contacts",
                    "crm.opportunities",
                    "employment-records",
                    "finance.payments",
                    "users",
                }
            );

        // Verify 5 menu-targeted RoleWorkspaceEntryPolicy rows
        var wsPolicies = await verifyDb
            .RoleWorkspaceEntryPolicies.IgnoreQueryFilters()
            .Include(p => p.Workspace)
            .Include(p => p.MenuItem)
            .Where(p => roleIds.Contains(p.RoleId) && !p.IsDeleted)
            .ToListAsync();
        wsPolicies.Should().HaveCount(5);

        // Verify FLS effective evaluation across MR-01..MR-05 personas
        await AssertMultiRoleMergeParityAsync(verifyDb, scripeTenant.Id);
    }

    [Fact]
    public async Task SeedDevAsync_UpgradesLegacyFourRoleAndPluginsLeakedDevDb_WhilePreservingCustomRoles()
    {
        var dbName = $"ScripeLegacyUpgrade_{Guid.NewGuid():N}";
        await using var sp = BuildSeedServiceProvider(dbName);
        var permProviders = DiscoverProviders<IModulePermissionProvider>();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["ASPNETCORE_ENVIRONMENT"] = "Development" }
            )
            .Build();
        var hasher = sp.GetRequiredService<IPasswordHasher>();

        List<Permission> catalogPerms;
        Guid scripeId;
        Guid saRoleId;
        await using (var setupScope = sp.CreateAsyncScope())
        {
            var db = setupScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            catalogPerms = await PermissionSeeder.SyncFromProvidersAsync(
                db,
                permProviders,
                NullLogger.Instance,
                CancellationToken.None
            );
            await ScripeInternalTenantSeeder.SyncAsync(
                db,
                hasher,
                config,
                null,
                NullLogger.Instance,
                CancellationToken.None
            );
            await RoleAndUserSeeder.SyncAsync(
                db,
                hasher,
                catalogPerms,
                NullLogger.Instance,
                CancellationToken.None,
                permProviders,
                config
            );

            var scripe = await db
                .Tenants.IgnoreQueryFilters()
                .FirstAsync(t => t.Code == InternalTenantConstants.ScripeTenantCode);
            scripeId = scripe.Id;

            var saRole = await db
                .Roles.IgnoreQueryFilters()
                .FirstAsync(r =>
                    r.TenantId == scripeId
                    && r.Code == InternalTenantConstants.ScripeTenantSuperUserRoleCode
                );
            saRoleId = saRole.Id;

            // Inject legacy Plugins + Marketplace leak into SCRIPE & T_SCRIPE_SA + legacy stale CRM role
            var leakedPerms = catalogPerms
                .Where(p => p.RequiredModule is "Plugins" or "Marketplace")
                .Take(4)
                .ToList();
            foreach (var leaked in leakedPerms)
            {
                await db.TenantPermissions.AddAsync(
                    new TenantPermission
                    {
                        Id = Guid.NewGuid(),
                        TenantId = scripeId,
                        PermissionId = leaked.Id,
                        AssignedBy = saRoleId,
                        AssignedAt = DateTime.UtcNow,
                        CreatedAt = DateTime.UtcNow,
                    }
                );
                await db.RolePermissions.AddAsync(
                    new RolePermission
                    {
                        Id = Guid.NewGuid(),
                        RoleId = saRoleId,
                        PermissionId = leaked.Id,
                        ScopeOverride = "own_tenant",
                        RestrictedFieldsJson = "[]",
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                    }
                );
            }

            await db.Roles.AddAsync(
                new Role
                {
                    Id = Guid.NewGuid(),
                    TenantId = scripeId,
                    Code = "T_SCRIPE_CRM_MANAGER",
                    NameEn = "Legacy Director",
                    NameAr = "قديم",
                    Priority = 120,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                }
            );
            await db.Roles.AddAsync(
                new Role
                {
                    Id = Guid.NewGuid(),
                    TenantId = scripeId,
                    Code = "T_CUSTOM_OPERATOR",
                    NameEn = "Operator Custom Role",
                    NameAr = "دور مخصص",
                    Priority = 150,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                }
            );
            await db.SaveChangesAsync();
        }

        await new IdentityDevDataSeeder().SeedDevAsync(sp);
        await using (var postRestart = sp.CreateAsyncScope())
        {
            var db = postRestart.ServiceProvider.GetRequiredService<IdentityDbContext>();
            await RoleAndUserSeeder.SyncAsync(
                db,
                hasher,
                catalogPerms,
                NullLogger.Instance,
                CancellationToken.None,
                permProviders,
                config
            );
        }

        await using var verifyScope = sp.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<IdentityDbContext>();

        var activeTenantPerms = await verifyDb
            .TenantPermissions.IgnoreQueryFilters()
            .Include(tp => tp.Permission)
            .Where(tp => tp.TenantId == scripeId && !tp.IsDeleted)
            .ToListAsync();
        activeTenantPerms.Should().HaveCount(541);
        activeTenantPerms
            .Should()
            .NotContain(tp => tp.Permission.RequiredModule is "Plugins" or "Marketplace");

        var crmManager = await verifyDb
            .Roles.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstAsync(r => r.TenantId == scripeId && r.Code == "T_SCRIPE_CRM_MANAGER");
        crmManager.Priority.Should().Be(40);
        crmManager.DefaultLandingTarget.Should().Be("workspace:crm");

        var customExists = await verifyDb
            .Roles.IgnoreQueryFilters()
            .AnyAsync(r => r.TenantId == scripeId && r.Code == "T_CUSTOM_OPERATOR" && !r.IsDeleted);
        customExists.Should().BeTrue("operator-created custom roles must be preserved");
    }

    private static async Task AssertMultiRoleMergeParityAsync(
        IdentityDbContext verifyDb,
        Guid scripeId
    )
    {
        var catalog = (await verifyDb.Permissions.AsNoTracking().ToListAsync()).ToDictionary(
            p => p.PermissionCode,
            p => p.Resource,
            StringComparer.OrdinalIgnoreCase
        );
        var knownResources = catalog.Values.ToHashSet(StringComparer.OrdinalIgnoreCase);

        async Task<(
            Dictionary<string, List<string>> Fls,
            List<string> Perms,
            string WinningLanding
        )> ResolveAsync(string username)
        {
            var user = await verifyDb
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstAsync(a => a.TenantId == scripeId && a.Username == username);

            var directRoleIds = await verifyDb
                .UserRoles.IgnoreQueryFilters()
                .Where(ar => ar.UserId == user.Id && ar.TenantId == scripeId && !ar.IsDeleted)
                .Select(ar => ar.RoleId)
                .ToListAsync();

            var groupIds = await verifyDb
                .UserGroupMemberships.IgnoreQueryFilters()
                .Where(aug => aug.UserId == user.Id && !aug.IsDeleted)
                .Select(aug => aug.UserGroupId)
                .ToListAsync();

            var groupRoleIds = await verifyDb
                .UserGroupRoles.IgnoreQueryFilters()
                .Where(ugr => groupIds.Contains(ugr.UserGroupId) && !ugr.IsDeleted)
                .Select(ugr => ugr.RoleId)
                .ToListAsync();

            var activeRoleIds = directRoleIds.Concat(groupRoleIds).Distinct().ToList();
            var roles = await verifyDb
                .Roles.IgnoreQueryFilters()
                .Where(r => activeRoleIds.Contains(r.Id) && !r.IsDeleted && r.IsActive)
                .OrderBy(r => r.Priority)
                .ToListAsync();

            var grants = await verifyDb
                .RolePermissions.IgnoreQueryFilters()
                .Include(rp => rp.Permission)
                .Where(rp => activeRoleIds.Contains(rp.RoleId) && !rp.IsDeleted && rp.IsActive)
                .ToListAsync();

            var groupRestrictions = await verifyDb
                .UserGroupRestrictions.IgnoreQueryFilters()
                .Where(r => groupIds.Contains(r.UserGroupId) && !r.IsDeleted)
                .Select(r => new KeyValuePair<string, string>(
                    r.PermissionCode,
                    r.RestrictedFieldsJson
                ))
                .ToListAsync();

            var fls = FieldLevelSecurityMergeHelper.ComputeEffectiveRestrictedFields(
                grants.Select(g => new RoleFieldRestrictionGrant(
                    g.RoleId,
                    g.Permission.Resource,
                    g.Permission.Action,
                    g.RestrictedFieldsJson
                )),
                groupRestrictions,
                catalog,
                knownResources
            );

            return (
                fls,
                grants.Select(g => g.Permission.PermissionCode).Distinct().ToList(),
                roles.First().DefaultLandingTarget!
            );
        }

        // MR-01: CRM Rep (60) + HR Coord (75)
        var (mr01Fls, _, mr01Landing) = await ResolveAsync("scripe_mr_crm_hr");
        mr01Landing.Should().Be("workspace:crm");
        mr01Fls["crm.opportunities"]
            .Should()
            .Contain(["estimatedAmount", "closeNotes", "approvalEvidenceRef"]);
        mr01Fls["crm.opportunities"].Should().HaveCount(3);
        mr01Fls["employment-records"].Should().Contain(["startDate", "endDate", "employmentType"]);
        mr01Fls["employment-records"].Should().HaveCount(3);

        // MR-02: CRM Manager (40) + Fin Acct (65) -> SoD blocks finance.refunds.approve
        var (mr02Fls, mr02Perms, mr02Landing) = await ResolveAsync("scripe_mr_crm_fin");
        mr02Landing.Should().Be("workspace:crm");
        mr02Perms.Should().NotContain("finance.refunds.approve");
        mr02Fls.Should().NotContainKey("crm.opportunities");
        mr02Fls["finance.payments"].Should().Contain(["externalReference", "reason"]);
        mr02Fls["finance.payments"].Should().HaveCount(2);

        // MR-03: CRM Manager (40) + Employee (900)
        var (_, _, mr03Landing) = await ResolveAsync("scripe_mr_mgr_emp");
        mr03Landing.Should().Be("workspace:crm");

        // MR-04: Rep (60) + Manager (40) -> Manager unrestricts crm.opportunities via intersection
        var (mr04Fls, _, _) = await ResolveAsync("scripe_mr_rep_mgr");
        mr04Fls.Should().NotContainKey("crm.opportunities");

        // MR-05: CRM Manager (40) + GRP_SCRIPE_PII_MASKED -> 5 dotted caps forced!
        var (mr05Fls, _, _) = await ResolveAsync("scripe_mr_pii_masked");
        mr05Fls["crm.opportunities"]
            .Should()
            .Contain([
                "estimatedAmount",
                "directCreateRationale",
                "closeNotes",
                "approvalEvidenceRef",
            ]);
        mr05Fls["crm.opportunities"].Should().HaveCount(4);
        mr05Fls["users"].Should().Contain(["phoneNumber", "email", "notes", "lastLoginAt"]);
        mr05Fls["users"].Should().HaveCount(4);
        mr05Fls["contacts"].Should().Contain(["linkedUserId", "linkedCustomerAccountId"]);
        mr05Fls["contacts"].Should().HaveCount(2);
    }

    private static ServiceProvider BuildSeedServiceProvider(string dbName)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        services.AddScoped<IdentityDbContext>(_ => new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions()
        ));
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Hash(Arg.Any<string>()).Returns(ci => $"HASHED::{ci.Arg<string>()}");
        services.AddSingleton(hasher);
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.EncryptString(Arg.Any<string>()).Returns(ci => $"enc:{ci.Arg<string>()}");
        services.AddSingleton(idEncryption);
        return services.BuildServiceProvider();
    }

    private static IReadOnlyList<T> DiscoverProviders<T>()
        where T : class
    {
        var root = typeof(global::API.Extensions.ModuleRegistration).Assembly;
        var loaded = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase)
        {
            [root.GetName().Name!] = root,
        };
        var queue = new Queue<Assembly>();
        queue.Enqueue(root);

        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            foreach (var r in cur.GetReferencedAssemblies())
            {
                if (
                    r.Name is null
                    || loaded.ContainsKey(r.Name)
                    || r.Name.StartsWith("System", StringComparison.OrdinalIgnoreCase)
                    || r.Name.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase)
                    || r.Name.StartsWith("AstraFlow", StringComparison.OrdinalIgnoreCase)
                )
                {
                    continue;
                }

                try
                {
                    var asm = Assembly.Load(r);
                    loaded[r.Name] = asm;
                    queue.Enqueue(asm);
                }
                catch
                {
                    // Ignore non-module runtime assemblies
                }
            }
        }

        return loaded
            .Values.SelectMany(a => a.GetTypes())
            .Where(t =>
                t is { IsClass: true, IsAbstract: false }
                && typeof(T).IsAssignableFrom(t)
                && t.GetConstructor(Type.EmptyTypes) is not null
            )
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .Select(t => (T)Activator.CreateInstance(t)!)
            .ToList();
    }
}
