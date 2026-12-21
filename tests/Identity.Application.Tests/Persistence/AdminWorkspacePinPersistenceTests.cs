using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Identity.Application.Commands.Menu;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Identity.Application.Tests.Persistence;

/// <summary>
/// End-to-end EF Core persistence tests for <see cref="AdminWorkspacePinRepository"/>,
/// <see cref="ToggleWorkspacePinCommandHandler"/>, and <see cref="BootstrapAdminPinsCommandHandler"/>
/// exercising <c>BaseDbContext.HandleAuditableEntities</c> soft-delete and reactivation semantics.
/// </summary>
public sealed class AdminWorkspacePinPersistenceTests
{
    [Fact]
    public async Task Pin_UnpinSoftDelete_And_RepinReactivate_WorkEndToEnd_WithRealIdentityDbContext()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var adminWs = CreateWorkspace("admin", WorkspaceType.Admin, WorkspaceContextScope.Both, 0);
        var crmWs = CreateWorkspace(
            "crm",
            WorkspaceType.Module,
            WorkspaceContextScope.TenantOnly,
            1,
            featureFlag: "CRM.Enabled"
        );

        var currentUser = CreateCurrentUser(adminId, tenantId, isSuperAdmin: true);
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;

        await SeedTenantAdminAndWorkspacesAsync(
            options,
            currentUser,
            tenantId,
            adminId,
            adminWs,
            crmWs
        );

        // 1. Fresh admin starts with zero pins on both workspaces (no synthetic default pin);
        //    explicitly pinning "admin" (@ 0) then "crm" (@ 10) persists only requested pins.
        await using (var preCheckDb = CreateDbContext(options, currentUser))
        {
            var initialWorkspaces = await CreateWorkspacesQueryHandler(preCheckDb, currentUser)
                .Handle(new GetAuthorizedWorkspacesQuery(), CancellationToken.None);
            initialWorkspaces.IsSuccess.Should().BeTrue();
            initialWorkspaces
                .Value.Single(w => w.WorkspaceKey == "admin")
                .IsPinned.Should()
                .BeFalse();
            initialWorkspaces
                .Value.Single(w => w.WorkspaceKey == "admin")
                .PinSortOrder.Should()
                .BeNull();
            initialWorkspaces
                .Value.Single(w => w.WorkspaceKey == "crm")
                .IsPinned.Should()
                .BeFalse();
            (await new AdminWorkspacePinRepository(preCheckDb).HasAnyPinsAsync(adminId, tenantId))
                .Should()
                .BeFalse();
        }

        await using (var db = CreateDbContext(options, currentUser))
        {
            var handler = CreateToggleHandler(db, currentUser);

            var pinAdmin = await handler.Handle(
                new ToggleWorkspacePinCommand("admin"),
                CancellationToken.None
            );
            pinAdmin.IsSuccess.Should().BeTrue();
            pinAdmin.Value.IsPinned.Should().BeTrue();
            pinAdmin.Value.PinSortOrder.Should().Be(0);

            var pinCrm = await handler.Handle(
                new ToggleWorkspacePinCommand("crm"),
                CancellationToken.None
            );
            pinCrm.IsSuccess.Should().BeTrue();
            pinCrm.Value.IsPinned.Should().BeTrue();
            pinCrm.Value.PinSortOrder.Should().Be(10);
        }

        // Verify active pins are visible through fresh context
        await using (var verifyDb = CreateDbContext(options, currentUser))
        {
            var repo = new AdminWorkspacePinRepository(verifyDb);
            var activePins = await repo.GetByAdminIdAsync(adminId, tenantId);
            activePins.Select(p => p.WorkspaceId).Should().Equal([adminWs.Id, crmWs.Id]);
            activePins.Select(p => p.SortOrder).Should().Equal([0, 10]);
            (await repo.HasAnyPinsAsync(adminId, tenantId)).Should().BeTrue();
            (await repo.GetNextSortOrderAsync(adminId, tenantId)).Should().Be(20);
        }

        // 2. Unpin CRM (higher SortOrder = 10) -> BaseDbContext soft-deletes it
        await using (var db = CreateDbContext(options, currentUser))
        {
            var handler = CreateToggleHandler(db, currentUser);
            var unpinCrm = await handler.Handle(
                new ToggleWorkspacePinCommand("crm"),
                CancellationToken.None
            );

            unpinCrm.IsSuccess.Should().BeTrue();
            unpinCrm.Value.IsPinned.Should().BeFalse();
            unpinCrm.Value.PinSortOrder.Should().BeNull();
        }

        // Verify CRM pin row is persisted with IsDeleted == true, excluded from active queries and GetNextSortOrderAsync
        await using (var verifyDb = CreateDbContext(options, currentUser))
        {
            var repo = new AdminWorkspacePinRepository(verifyDb);

            var crmActive = await repo.GetAsync(adminId, tenantId, crmWs.Id);
            crmActive.Should().BeNull();

            var crmIncludingDeleted = await repo.GetIncludingDeletedAsync(
                adminId,
                tenantId,
                crmWs.Id
            );
            crmIncludingDeleted.Should().NotBeNull();
            crmIncludingDeleted!.IsDeleted.Should().BeTrue();
            crmIncludingDeleted.DeletedAt.Should().NotBeNull();
            crmIncludingDeleted.DeletedBy.Should().Be(adminId);

            var activePins = await repo.GetByAdminIdAsync(adminId, tenantId);
            activePins.Should().ContainSingle().Which.WorkspaceId.Should().Be(adminWs.Id);

            // Max active SortOrder is 0 (adminWs), ignoring deleted crmWs (SortOrder 10) -> next is 10
            (await repo.GetNextSortOrderAsync(adminId, tenantId)).Should().Be(10);
            (await repo.HasAnyPinsAsync(adminId, tenantId)).Should().BeTrue();

            var workspacesResult = await CreateWorkspacesQueryHandler(verifyDb, currentUser)
                .Handle(new GetAuthorizedWorkspacesQuery(), CancellationToken.None);
            workspacesResult.IsSuccess.Should().BeTrue();
            workspacesResult
                .Value.Single(w => w.WorkspaceKey == "admin")
                .IsPinned.Should()
                .BeTrue();
            var unpinnedCrmStub = workspacesResult.Value.Single(w => w.WorkspaceKey == "crm");
            unpinnedCrmStub.IsPinned.Should().BeFalse();
            unpinnedCrmStub.PinSortOrder.Should().BeNull();

            var navResult = await CreateNavigationQueryHandler(verifyDb, currentUser)
                .Handle(new GetAuthorizedNavigationQuery(), CancellationToken.None);
            navResult.IsSuccess.Should().BeTrue();
            navResult
                .Value.WorkspaceGroups.Single(g => g.WorkspaceKey == "crm")
                .IsPinned.Should()
                .BeFalse();
        }

        // 3. Unpin the last active workspace ("admin") -> all pins are now soft-deleted
        await using (var db = CreateDbContext(options, currentUser))
        {
            var handler = CreateToggleHandler(db, currentUser);
            var unpinAdmin = await handler.Handle(
                new ToggleWorkspacePinCommand("admin"),
                CancellationToken.None
            );

            unpinAdmin.IsSuccess.Should().BeTrue();
            unpinAdmin.Value.IsPinned.Should().BeFalse();
            unpinAdmin.Value.PinSortOrder.Should().BeNull();
        }

        await using (var verifyDb = CreateDbContext(options, currentUser))
        {
            var repo = new AdminWorkspacePinRepository(verifyDb);

            (await repo.GetByAdminIdAsync(adminId, tenantId)).Should().BeEmpty();
            (await repo.GetAsync(adminId, tenantId, adminWs.Id)).Should().BeNull();
            (await repo.GetAsync(adminId, tenantId, crmWs.Id)).Should().BeNull();

            // HasAnyPinsAsync must STILL return true so BootstrapAdminPinsCommandHandler respects unpin history
            (await repo.HasAnyPinsAsync(adminId, tenantId)).Should().BeTrue();

            // GetNextSortOrderAsync ignores all deleted pins -> starts cleanly back at 0
            (await repo.GetNextSortOrderAsync(adminId, tenantId)).Should().Be(0);

            var bootstrapHandler = new BootstrapAdminPinsCommandHandler(
                currentUser,
                new WorkspaceRepository(verifyDb),
                new MenuItemRepository(verifyDb),
                repo,
                new IdentityUnitOfWork(verifyDb),
                Substitute.For<IFeatureChecker>()
            );
            var bootstrapResult = await bootstrapHandler.Handle(
                new BootstrapAdminPinsCommand(),
                CancellationToken.None
            );
            bootstrapResult.IsSuccess.Should().BeTrue();
            bootstrapResult.Value.Should().BeFalse();
            (await repo.GetByAdminIdAsync(adminId, tenantId)).Should().BeEmpty();
        }

        // 4. Re-pin CRM via ToggleWorkspacePinCommandHandler -> reactivates the existing row in place
        await using (var db = CreateDbContext(options, currentUser))
        {
            var handler = CreateToggleHandler(db, currentUser);
            var repinCrm = await handler.Handle(
                new ToggleWorkspacePinCommand("crm"),
                CancellationToken.None
            );

            repinCrm.IsSuccess.Should().BeTrue();
            repinCrm.Value.IsPinned.Should().BeTrue();
            repinCrm.Value.PinSortOrder.Should().Be(0);
        }

        await using (var verifyDb = CreateDbContext(options, currentUser))
        {
            var repo = new AdminWorkspacePinRepository(verifyDb);
            var activePins = await repo.GetByAdminIdAsync(adminId, tenantId);
            var reactivated = activePins.Should().ContainSingle().Subject;

            reactivated.WorkspaceId.Should().Be(crmWs.Id);
            reactivated.IsDeleted.Should().BeFalse();
            reactivated.DeletedAt.Should().BeNull();
            reactivated.DeletedBy.Should().BeNull();
            reactivated.SortOrder.Should().Be(0);
            reactivated.ModifiedAt.Should().NotBeNull();
            reactivated.ModifiedBy.Should().Be(adminId);

            // Confirm row was reactivated in place (no duplicate rows created)
            var totalRowsForCrm = await verifyDb
                .AdminWorkspacePins.AsNoTracking()
                .CountAsync(p =>
                    p.AdminId == adminId && p.TenantId == tenantId && p.WorkspaceId == crmWs.Id
                );
            totalRowsForCrm.Should().Be(1);

            var workspacesResult = await CreateWorkspacesQueryHandler(verifyDb, currentUser)
                .Handle(new GetAuthorizedWorkspacesQuery(), CancellationToken.None);
            workspacesResult.IsSuccess.Should().BeTrue();
            var reactivatedCrmStub = workspacesResult.Value.Single(w => w.WorkspaceKey == "crm");
            reactivatedCrmStub.IsPinned.Should().BeTrue();
            reactivatedCrmStub.PinSortOrder.Should().Be(0);

            var navResult = await CreateNavigationQueryHandler(verifyDb, currentUser)
                .Handle(new GetAuthorizedNavigationQuery(), CancellationToken.None);
            navResult.IsSuccess.Should().BeTrue();
            var reactivatedCrmGroup = navResult.Value.WorkspaceGroups.Single(g =>
                g.WorkspaceKey == "crm"
            );
            reactivatedCrmGroup.IsPinned.Should().BeTrue();
            reactivatedCrmGroup.PinSortOrder.Should().Be(0);
        }
    }

    [Fact]
    public async Task PlatformScopedPins_WithNullTenantId_FilterSoftDeleteAndReactivateCleanly()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var adminId = Guid.NewGuid();
        var adminWs = CreateWorkspace("admin", WorkspaceType.Admin, WorkspaceContextScope.Both, 0);
        var currentUser = CreateCurrentUser(adminId, tenantId: null, isSuperAdmin: true);

        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;

        await using (var seedDb = CreateDbContext(options, currentUser))
        {
            await seedDb.Database.EnsureCreatedAsync();
            seedDb.Admins.Add(
                new Admin
                {
                    Id = adminId,
                    TenantId = null,
                    Username = "platform_super",
                    Email = "super@scripe.test",
                    PasswordHash = "HASH",
                    IsActive = true,
                    IsSuperAdmin = true,
                }
            );
            seedDb.Workspaces.Add(adminWs);
            await seedDb.SaveChangesAsync();
        }

        await using (var db = CreateDbContext(options, currentUser))
        {
            var handler = CreateToggleHandler(db, currentUser);
            // Fresh platform admin starts with zero pins -> first toggle pins "admin" explicitly
            var pinRes = await handler.Handle(
                new ToggleWorkspacePinCommand("admin"),
                CancellationToken.None
            );
            pinRes.IsSuccess.Should().BeTrue();
            pinRes.Value.IsPinned.Should().BeTrue();
            pinRes.Value.PinSortOrder.Should().Be(0);
        }

        await using (var db = CreateDbContext(options, currentUser))
        {
            var handler = CreateToggleHandler(db, currentUser);
            var unpinRes = await handler.Handle(
                new ToggleWorkspacePinCommand("admin"),
                CancellationToken.None
            );
            unpinRes.IsSuccess.Should().BeTrue();
            unpinRes.Value.IsPinned.Should().BeFalse();
            unpinRes.Value.PinSortOrder.Should().BeNull();
        }

        await using (var verifyDb = CreateDbContext(options, currentUser))
        {
            var repo = new AdminWorkspacePinRepository(verifyDb);
            (await repo.GetByAdminIdAsync(adminId, null)).Should().BeEmpty();
            (await repo.GetAsync(adminId, null, adminWs.Id)).Should().BeNull();
            (await repo.HasAnyPinsAsync(adminId, null)).Should().BeTrue();
            (await repo.GetNextSortOrderAsync(adminId, null)).Should().Be(0);
            var marker = await repo.GetIncludingDeletedAsync(adminId, null, adminWs.Id);
            marker.Should().NotBeNull();
            marker!.IsDeleted.Should().BeTrue();
            marker.DeletedBy.Should().Be(adminId);
        }

        await using (var db = CreateDbContext(options, currentUser))
        {
            var handler = CreateToggleHandler(db, currentUser);
            var repinRes = await handler.Handle(
                new ToggleWorkspacePinCommand("admin"),
                CancellationToken.None
            );
            repinRes.IsSuccess.Should().BeTrue();
            repinRes.Value.IsPinned.Should().BeTrue();
            repinRes.Value.PinSortOrder.Should().Be(0);
        }

        await using (var db = CreateDbContext(options, currentUser))
        {
            var handler = CreateToggleHandler(db, currentUser);
            var unpinAgain = await handler.Handle(
                new ToggleWorkspacePinCommand("admin"),
                CancellationToken.None
            );
            unpinAgain.IsSuccess.Should().BeTrue();
            unpinAgain.Value.IsPinned.Should().BeFalse();
        }

        await using (var db = CreateDbContext(options, currentUser))
        {
            var handler = CreateToggleHandler(db, currentUser);
            var repinAgain = await handler.Handle(
                new ToggleWorkspacePinCommand("admin"),
                CancellationToken.None
            );
            repinAgain.IsSuccess.Should().BeTrue();
            repinAgain.Value.IsPinned.Should().BeTrue();
            repinAgain.Value.PinSortOrder.Should().Be(0);
        }

        await using (var verifyDb = CreateDbContext(options, currentUser))
        {
            var repo = new AdminWorkspacePinRepository(verifyDb);
            var active = await repo.GetByAdminIdAsync(adminId, null);
            var pin = active.Should().ContainSingle().Subject;
            pin.IsDeleted.Should().BeFalse();
            pin.DeletedAt.Should().BeNull();
            pin.DeletedBy.Should().BeNull();
            pin.ModifiedAt.Should().NotBeNull();
        }
    }

    private static async Task SeedTenantAdminAndWorkspacesAsync(
        DbContextOptions<SqlServerIdentityDbContext> options,
        ICurrentUser currentUser,
        Guid tenantId,
        Guid adminId,
        params Workspace[] workspaces
    )
    {
        await using var seedDb = CreateDbContext(options, currentUser);
        await seedDb.Database.EnsureCreatedAsync();

        seedDb.Tenants.Add(
            new Tenant
            {
                Id = tenantId,
                Name = "Al-Ahly Sporting Club",
                Code = "AHLY",
            }
        );
        seedDb.Admins.Add(
            new Admin
            {
                Id = adminId,
                TenantId = tenantId,
                Username = "ahly_admin",
                Email = "admin@ahly.test",
                PasswordHash = "HASH",
                IsActive = true,
                IsSuperAdmin = true,
            }
        );
        seedDb.Workspaces.AddRange(workspaces);
        await seedDb.SaveChangesAsync();
    }

    private static SqlServerIdentityDbContext CreateDbContext(
        DbContextOptions<SqlServerIdentityDbContext> options,
        ICurrentUser currentUser
    ) => new(options, new DatabaseOptions { Provider = "SqlServer" }, currentUser);

    private static ToggleWorkspacePinCommandHandler CreateToggleHandler(
        IdentityDbContext db,
        ICurrentUser currentUser
    )
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);

        return new ToggleWorkspacePinCommandHandler(
            currentUser,
            new WorkspaceRepository(db),
            new AdminWorkspacePinRepository(db),
            new MenuItemRepository(db),
            new IdentityUnitOfWork(db),
            featureChecker
        );
    }

    private static GetAuthorizedWorkspacesQueryHandler CreateWorkspacesQueryHandler(
        IdentityDbContext db,
        ICurrentUser currentUser
    )
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .GetEnabledFlagsAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<string>(["CRM.Enabled"], StringComparer.OrdinalIgnoreCase));

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("N"));

        return new GetAuthorizedWorkspacesQueryHandler(
            new WorkspaceRepository(db),
            new MenuItemRepository(db),
            currentUser,
            featureChecker,
            idEncryption,
            new AdminWorkspacePinRepository(db)
        );
    }

    private static GetAuthorizedNavigationQueryHandler CreateNavigationQueryHandler(
        IdentityDbContext db,
        ICurrentUser currentUser
    )
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .GetEnabledFlagsAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<string>(["CRM.Enabled"], StringComparer.OrdinalIgnoreCase));

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("N"));

        return new GetAuthorizedNavigationQueryHandler(
            new MenuItemRepository(db),
            new RoleMenuItemRepository(db),
            new TenantMenuOverrideRepository(db),
            new AdminRepository(db, currentUser),
            new WorkspaceRepository(db),
            currentUser,
            featureChecker,
            idEncryption,
            new AdminWorkspacePinRepository(db)
        );
    }

    private static ICurrentUser CreateCurrentUser(Guid adminId, Guid? tenantId, bool isSuperAdmin)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(adminId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.ContextTenantId.Returns(tenantId);
        currentUser.ClaimTenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.IsSuperAdmin.Returns(isSuperAdmin);
        currentUser.IsSystemProtectedAdmin.Returns(isSuperAdmin);
        currentUser.Permissions.Returns(Array.Empty<string>());
        return currentUser;
    }

    private static Workspace CreateWorkspace(
        string key,
        WorkspaceType type,
        WorkspaceContextScope scope,
        int sortOrder,
        string? featureFlag = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            Key = key,
            NameEn = key.ToUpperInvariant(),
            NameAr = key.ToUpperInvariant(),
            Type = type,
            ContextScope = scope,
            SortOrder = sortOrder,
            FeatureFlag = featureFlag,
            IsEnabled = true,
        };
}
