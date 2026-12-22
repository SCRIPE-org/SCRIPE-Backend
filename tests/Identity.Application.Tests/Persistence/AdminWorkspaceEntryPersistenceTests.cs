using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Identity.Application.Commands.Role;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Identity.Application.Tests.Persistence;

/// <summary>
/// End-to-end EF Core and SQLite relational persistence tests for
/// <see cref="RoleWorkspaceEntryPolicyRepository"/> and <see cref="AdminWorkspaceEntryPreferenceRepository"/>,
/// verifying schema/FK/index invariants, soft-delete reactivation, and multi-context isolation.
/// </summary>
public sealed class AdminWorkspaceEntryPersistenceTests
{
    [Fact]
    public async Task ModelMetadata_EnforcesSchemaParity_CascadeOnlyOnOwners_NoActionOnTargets_AndShortIndexes()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;

        await using var db = new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions { Provider = "SqlServer" }
        );

        var policyType = db.Model.FindEntityType(typeof(RoleWorkspaceEntryPolicy))!;
        policyType.Should().NotBeNull();
        policyType.GetTableName().Should().Be("RoleWorkspaceEntryPolicies");
        policyType.GetSchema().Should().Be("identity");

        var policyFks = policyType
            .GetForeignKeys()
            .ToDictionary(fk => fk.Properties.Single().Name, fk => fk.DeleteBehavior);
        policyFks["RoleId"].Should().Be(DeleteBehavior.Cascade);
        policyFks["WorkspaceId"].Should().Be(DeleteBehavior.NoAction);
        policyFks["MenuItemId"].Should().Be(DeleteBehavior.NoAction);

        var policyIndexes = policyType.GetIndexes().ToList();
        policyIndexes
            .Select(i => i.GetDatabaseName()!)
            .Should()
            .AllSatisfy(name => name.Length.Should().BeLessThanOrEqualTo(30));
        var policyUx = policyIndexes.Single(i => i.GetDatabaseName() == "UX_ROLE_WS_ENTRY_POL");
        policyUx.IsUnique.Should().BeTrue();
        policyUx.GetFilter().Should().BeNull();
        policyUx.Properties.Select(p => p.Name).Should().Equal(["RoleId", "WorkspaceId"]);

        var prefType = db.Model.FindEntityType(typeof(UserWorkspaceEntryPreference))!;
        prefType.Should().NotBeNull();
        prefType.GetTableName().Should().Be("AdminWorkspaceEntryPreferences");
        prefType.GetSchema().Should().Be("identity");

        var contextKeyProp = prefType.FindProperty(
            nameof(UserWorkspaceEntryPreference.ContextKey)
        )!;
        contextKeyProp.IsNullable.Should().BeFalse();
        contextKeyProp.GetMaxLength().Should().Be(64);
        contextKeyProp.IsUnicode().Should().Be(false);

        var prefFks = prefType
            .GetForeignKeys()
            .ToDictionary(fk => fk.Properties.Single().Name, fk => fk.DeleteBehavior);
        prefFks["AdminId"].Should().Be(DeleteBehavior.Cascade);
        prefFks["WorkspaceId"].Should().Be(DeleteBehavior.NoAction);
        prefFks["MenuItemId"].Should().Be(DeleteBehavior.NoAction);

        var prefIndexes = prefType.GetIndexes().ToList();
        prefIndexes
            .Select(i => i.GetDatabaseName()!)
            .Should()
            .AllSatisfy(name => name.Length.Should().BeLessThanOrEqualTo(30));
        var prefUx = prefIndexes.Single(i => i.GetDatabaseName() == "UX_ADMIN_WS_ENTRY_PREF");
        prefUx.IsUnique.Should().BeTrue();
        prefUx.GetFilter().Should().BeNull();
        prefUx
            .Properties.Select(p => p.Name)
            .Should()
            .Equal(["AdminId", "ContextKey", "WorkspaceId"]);
    }

    [Fact]
    public async Task RolePolicy_And_AdminPreference_SoftDelete_And_InPlaceReactivation_RespectUniqueIndexes()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var wsId = Guid.NewGuid();
        var leadsId = Guid.NewGuid();
        var dealsId = Guid.NewGuid();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.TenantId.Returns(tenantId);

        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;

        await using (var seedDb = CreateDbContext(options, currentUser))
        {
            await seedDb.Database.EnsureCreatedAsync();
            seedDb.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Ahly",
                    Code = "AHLY",
                }
            );
            seedDb.Users.Add(
                new global::Identity.Domain.Entities.User
                {
                    Id = adminId,
                    TenantId = tenantId,
                    Username = "ahly_admin",
                    Email = "a@ahly.test",
                    PasswordHash = "HASH",
                    IsActive = true,
                }
            );
            seedDb.Roles.Add(
                new Role
                {
                    Id = roleId,
                    TenantId = tenantId,
                    NameEn = "Sales",
                    NameAr = "مبيعات",
                    Code = "SALES",
                    Priority = 10,
                    IsActive = true,
                }
            );
            seedDb.Workspaces.Add(
                new Workspace
                {
                    Id = wsId,
                    Key = "crm",
                    NameEn = "CRM",
                    NameAr = "المبيعات",
                    Type = WorkspaceType.Module,
                    ContextScope = WorkspaceContextScope.Both,
                    SortOrder = 2,
                    IsEnabled = true,
                }
            );
            seedDb.MenuItems.AddRange(
                new MenuItem
                {
                    Id = leadsId,
                    Slug = "crm-leads",
                    NameEn = "Leads",
                    NameAr = "العملاء",
                    Href = "/crm/leads",
                    WorkspaceId = wsId,
                    Order = 1,
                    IsActive = true,
                },
                new MenuItem
                {
                    Id = dealsId,
                    Slug = "crm-deals",
                    NameEn = "Deals",
                    NameAr = "الصفقات",
                    Href = "/crm/deals",
                    WorkspaceId = wsId,
                    Order = 2,
                    IsActive = true,
                }
            );
            await seedDb.SaveChangesAsync();
        }

        // 1. Insert role policy + admin preferences across TWO contexts ("platform" & tenant)
        var tenantCtx = UserWorkspaceEntryPreference.NormalizeContextKey(tenantId);
        Guid originalPolicyId;
        Guid originalPrefId;

        await using (var db = CreateDbContext(options, currentUser))
        {
            var policyRepo = new RoleWorkspaceEntryPolicyRepository(db);
            var prefRepo = new AdminWorkspaceEntryPreferenceRepository(db);

            var pol = RoleWorkspaceEntryPolicy.Create(roleId, wsId, leadsId, isEnforced: true);
            originalPolicyId = pol.Id;
            await policyRepo.AddAsync(pol);

            var tenantPref = UserWorkspaceEntryPreference.Create(
                adminId,
                tenantId.ToString("D").ToUpperInvariant(),
                wsId,
                leadsId
            );
            originalPrefId = tenantPref.Id;
            await prefRepo.AddAsync(tenantPref);

            var platformPref = UserWorkspaceEntryPreference.Create(
                adminId,
                "platform",
                wsId,
                dealsId
            );
            await prefRepo.AddAsync(platformPref);

            await db.SaveChangesAsync();
        }

        await using (var verifyDb = CreateDbContext(options, currentUser))
        {
            var policyRepo = new RoleWorkspaceEntryPolicyRepository(verifyDb);
            var prefRepo = new AdminWorkspaceEntryPreferenceRepository(verifyDb);

            (await policyRepo.GetByRoleIdsAsync([roleId])).Should().ContainSingle();
            (await prefRepo.GetByAdminAndContextAsync(adminId, tenantCtx))
                .Should()
                .ContainSingle()
                .Which.MenuItemId.Should()
                .Be(leadsId);
            (await prefRepo.GetByAdminAndContextAsync(adminId, "platform"))
                .Should()
                .ContainSingle()
                .Which.MenuItemId.Should()
                .Be(dealsId);
            (await prefRepo.GetByAdminIdAsync(adminId)).Should().HaveCount(2);
        }

        // 2. Remove triggers soft delete via BaseDbContext -> excluded from active queries, preserved in IncludingDeleted
        await using (var db = CreateDbContext(options, currentUser))
        {
            var policyRepo = new RoleWorkspaceEntryPolicyRepository(db);
            var prefRepo = new AdminWorkspaceEntryPreferenceRepository(db);

            var pol = (await policyRepo.GetAsync(roleId, wsId))!;
            var pref = (await prefRepo.GetAsync(adminId, tenantCtx, wsId))!;
            policyRepo.Remove(pol);
            prefRepo.Remove(pref);
            await db.SaveChangesAsync();
        }

        await using (var verifyDb = CreateDbContext(options, currentUser))
        {
            var policyRepo = new RoleWorkspaceEntryPolicyRepository(verifyDb);
            var prefRepo = new AdminWorkspaceEntryPreferenceRepository(verifyDb);

            (await policyRepo.GetByRoleIdsAsync([roleId])).Should().BeEmpty();
            (await policyRepo.GetAsync(roleId, wsId)).Should().BeNull();
            var deletedPol = await policyRepo.GetIncludingDeletedAsync(roleId, wsId);
            deletedPol.Should().NotBeNull();
            deletedPol!.IsDeleted.Should().BeTrue();
            deletedPol.DeletedBy.Should().Be(adminId);

            (await prefRepo.GetByAdminAndContextAsync(adminId, tenantCtx)).Should().BeEmpty();
            var deletedPref = await prefRepo.GetIncludingDeletedAsync(adminId, tenantCtx, wsId);
            deletedPref.Should().NotBeNull();
            deletedPref!.IsDeleted.Should().BeTrue();
            deletedPref.DeletedAt.Should().NotBeNull();
        }

        // 3. Reactivate in-place reuses exact PK without violating UX_ROLE_WS_ENTRY_POL or UX_ADMIN_WS_ENTRY_PREF
        await using (var db = CreateDbContext(options, currentUser))
        {
            var policyRepo = new RoleWorkspaceEntryPolicyRepository(db);
            var prefRepo = new AdminWorkspaceEntryPreferenceRepository(db);

            var deletedPol = (await policyRepo.GetIncludingDeletedAsync(roleId, wsId))!;
            deletedPol.Reactivate(dealsId, isEnforced: false);

            var deletedPref = (await prefRepo.GetIncludingDeletedAsync(adminId, tenantCtx, wsId))!;
            deletedPref.Reactivate(dealsId);

            await db.SaveChangesAsync();
        }

        await using (var verifyDb = CreateDbContext(options, currentUser))
        {
            var policyRepo = new RoleWorkspaceEntryPolicyRepository(verifyDb);
            var prefRepo = new AdminWorkspaceEntryPreferenceRepository(verifyDb);

            var pol = (await policyRepo.GetByRoleIdsAsync([roleId]))
                .Should()
                .ContainSingle()
                .Subject;
            pol.Id.Should().Be(originalPolicyId);
            pol.IsDeleted.Should().BeFalse();
            pol.DeletedAt.Should().BeNull();
            pol.IsEnforced.Should().BeFalse();
            pol.MenuItemId.Should().Be(dealsId);

            var pref = (await prefRepo.GetByAdminAndContextAsync(adminId, tenantCtx))
                .Should()
                .ContainSingle()
                .Subject;
            pref.Id.Should().Be(originalPrefId);
            pref.IsDeleted.Should().BeFalse();
            pref.DeletedAt.Should().BeNull();
            pref.MenuItemId.Should().Be(dealsId);
        }
    }

    [Fact]
    public async Task CloneRoleCommandHandler_PersistsClonedRoleAndWorkspaceEntryPolicies_InRealSqliteDbContext()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var permId = Guid.NewGuid();
        var sourceRoleId = Guid.NewGuid();
        var permissionlessRoleId = Guid.NewGuid();
        var wsId = Guid.NewGuid();
        var leadsId = Guid.NewGuid();
        var hubHomeId = Guid.NewGuid();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.HasPermissionForTenant("roles.create", tenantId).Returns(true);
        currentUser.Permissions.Returns(["crm.leads.view"]);
        currentUser.RestrictedFields.Returns(new Dictionary<string, List<string>>());
        currentUser.PermissionScopes.Returns(new Dictionary<string, string>());

        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;

        await using (var seedDb = CreateDbContext(options, currentUser))
        {
            await seedDb.Database.EnsureCreatedAsync();
            seedDb.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Ahly",
                    Code = "AHLY",
                }
            );
            seedDb.Permissions.Add(
                new Permission
                {
                    Id = permId,
                    Resource = "crm.leads",
                    Action = "view",
                }
            );
            seedDb.Workspaces.Add(
                new Workspace
                {
                    Id = wsId,
                    Key = "crm",
                    NameEn = "CRM",
                    NameAr = "المبيعات",
                    Type = WorkspaceType.Module,
                    ContextScope = WorkspaceContextScope.Both,
                    SortOrder = 2,
                    IsEnabled = true,
                }
            );
            seedDb.MenuItems.AddRange(
                new MenuItem
                {
                    Id = leadsId,
                    Slug = "crm-leads",
                    NameEn = "Leads",
                    NameAr = "العملاء",
                    Href = "/crm/leads",
                    Resource = "crm.leads",
                    WorkspaceId = wsId,
                    Order = 1,
                    IsActive = true,
                },
                new MenuItem
                {
                    Id = hubHomeId,
                    Slug = "crm-public",
                    NameEn = "Public",
                    NameAr = "عام",
                    Href = "/crm/public",
                    Resource = null,
                    WorkspaceId = wsId,
                    Order = 2,
                    IsActive = true,
                }
            );
            seedDb.Roles.AddRange(
                new Role
                {
                    Id = sourceRoleId,
                    TenantId = tenantId,
                    NameEn = "Sales Lead",
                    NameAr = "قائد مبيعات",
                    Code = "SALES_LEAD",
                    Priority = 5,
                    IsActive = true,
                },
                new Role
                {
                    Id = permissionlessRoleId,
                    TenantId = tenantId,
                    NameEn = "Public Viewer",
                    NameAr = "عارض عام",
                    Code = "PUBLIC_VIEWER",
                    Priority = 15,
                    IsActive = true,
                }
            );
            seedDb.RolePermissions.Add(
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = sourceRoleId,
                    PermissionId = permId,
                }
            );
            seedDb.RoleWorkspaceEntryPolicies.AddRange(
                RoleWorkspaceEntryPolicy.Create(sourceRoleId, wsId, leadsId, isEnforced: true),
                RoleWorkspaceEntryPolicy.Create(
                    permissionlessRoleId,
                    wsId,
                    hubHomeId,
                    isEnforced: false
                )
            );
            await seedDb.SaveChangesAsync();
        }

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        Guid clonedWithPermId;
        Guid clonedPermissionlessId;

        await using (var db = CreateDbContext(options, currentUser))
        {
            var handler = new CloneRoleCommandHandler(
                new RoleRepository(db),
                currentUser,
                localizer,
                roleWorkspaceEntryPolicyRepository: new RoleWorkspaceEntryPolicyRepository(db),
                unitOfWork: new IdentityUnitOfWork(db)
            );

            var res1 = await handler.Handle(
                new CloneRoleCommand(sourceRoleId, "Sales Clone", "نسخة", null, null),
                CancellationToken.None
            );
            res1.IsSuccess.Should().BeTrue();
            clonedWithPermId = res1.Value;

            var res2 = await handler.Handle(
                new CloneRoleCommand(permissionlessRoleId, "Viewer Clone", "نسخة 2", null, null),
                CancellationToken.None
            );
            res2.IsSuccess.Should().BeTrue();
            clonedPermissionlessId = res2.Value;
        }

        await using (var verifyDb = CreateDbContext(options, currentUser))
        {
            var policyRepo = new RoleWorkspaceEntryPolicyRepository(verifyDb);
            var roleRepo = new RoleRepository(verifyDb);

            var clonedRole1 = await roleRepo.GetWithPermissionsAsync(clonedWithPermId);
            clonedRole1.Should().NotBeNull();
            var clonedPol1 = (await policyRepo.GetByRoleIdAsync(clonedWithPermId))
                .Should()
                .ContainSingle()
                .Subject;
            clonedPol1.WorkspaceId.Should().Be(wsId);
            clonedPol1.MenuItemId.Should().Be(leadsId);
            clonedPol1.IsEnforced.Should().BeTrue();

            var clonedRole2 = await roleRepo.GetWithPermissionsAsync(clonedPermissionlessId);
            clonedRole2.Should().NotBeNull();
            var clonedPol2 = (await policyRepo.GetByRoleIdAsync(clonedPermissionlessId))
                .Should()
                .ContainSingle()
                .Subject;
            clonedPol2.MenuItemId.Should().Be(hubHomeId);
            clonedPol2.IsEnforced.Should().BeFalse();
        }
    }

    private static SqlServerIdentityDbContext CreateDbContext(
        DbContextOptions<SqlServerIdentityDbContext> options,
        ICurrentUser currentUser
    ) => new(options, new DatabaseOptions { Provider = "SqlServer" }, currentUser);
}
