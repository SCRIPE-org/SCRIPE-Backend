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
/// End-to-end EF Core persistence tests for <see cref="UserWorkspacePinRepository"/>,
/// <see cref="ToggleWorkspacePinCommandHandler"/>
/// exercising <c>BaseDbContext.HandleAuditableEntities</c> soft-delete and reactivation semantics.
/// </summary>
public sealed class UserWorkspacePinPersistenceTests
{
    [Fact]
    public async Task Pin_UnpinSoftDelete_And_RepinReactivate_WorkEndToEnd_WithRealIdentityDbContext()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var userWs = CreateWorkspace("user", WorkspaceType.User, WorkspaceContextScope.Both, 0);
        var crmWs = CreateWorkspace(
            "crm",
            WorkspaceType.Module,
            WorkspaceContextScope.TenantOnly,
            1,
            featureFlag: "CRM.Enabled"
        );

        var currentUser = CreateCurrentUser(userId, tenantId, isSuperUser: true);
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;

        await SeedTenantUserAndWorkspacesAsync(
            options,
            currentUser,
            tenantId,
            userId,
            userWs,
            crmWs
        );

        // 1. Fresh user starts with zero pins on both workspaces (no synthetic default pin);
        //    explicitly pinning "user" (@ 0) then "crm" (@ 10) persists only requested pins.
        await using (var preCheckDb = CreateDbContext(options, currentUser))
        {
            var initialWorkspaces = await CreateWorkspacesQueryHandler(preCheckDb, currentUser)
                .Handle(new GetAuthorizedWorkspacesQuery(), CancellationToken.None);
            initialWorkspaces.IsSuccess.Should().BeTrue();
            initialWorkspaces
                .Value.Single(w => w.WorkspaceKey == "user")
                .IsPinned.Should()
                .BeFalse();
            initialWorkspaces
                .Value.Single(w => w.WorkspaceKey == "user")
                .PinSortOrder.Should()
                .BeNull();
            initialWorkspaces
                .Value.Single(w => w.WorkspaceKey == "crm")
                .IsPinned.Should()
                .BeFalse();
            (await new UserWorkspacePinRepository(preCheckDb).HasAnyPinsAsync(userId, tenantId))
                .Should()
                .BeFalse();
        }

        await using (var db = CreateDbContext(options, currentUser))
        {
            var handler = CreateToggleHandler(db, currentUser);

            var pinUser = await handler.Handle(
                new ToggleWorkspacePinCommand("user"),
                CancellationToken.None
            );
            pinUser.IsSuccess.Should().BeTrue();
            pinUser.Value.IsPinned.Should().BeTrue();
            pinUser.Value.PinSortOrder.Should().Be(0);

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
            var repo = new UserWorkspacePinRepository(verifyDb);
            var activePins = await repo.GetByUserIdAsync(userId, tenantId);
            activePins.Select(p => p.WorkspaceId).Should().Equal([userWs.Id, crmWs.Id]);
            activePins.Select(p => p.SortOrder).Should().Equal([0, 10]);
            (await repo.HasAnyPinsAsync(userId, tenantId)).Should().BeTrue();
            (await repo.GetNextSortOrderAsync(userId, tenantId)).Should().Be(20);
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
            var repo = new UserWorkspacePinRepository(verifyDb);

            var crmActive = await repo.GetAsync(userId, tenantId, crmWs.Id);
            crmActive.Should().BeNull();

            var crmIncludingDeleted = await repo.GetIncludingDeletedAsync(
                userId,
                tenantId,
                crmWs.Id
            );
            crmIncludingDeleted.Should().NotBeNull();
            crmIncludingDeleted!.IsDeleted.Should().BeTrue();
            crmIncludingDeleted.DeletedAt.Should().NotBeNull();
            crmIncludingDeleted.DeletedBy.Should().Be(userId);

            var activePins = await repo.GetByUserIdAsync(userId, tenantId);
            activePins.Should().ContainSingle().Which.WorkspaceId.Should().Be(userWs.Id);

            // Max active SortOrder is 0 (userWs), ignoring deleted crmWs (SortOrder 10) -> next is 10
            (await repo.GetNextSortOrderAsync(userId, tenantId))
                .Should()
                .Be(10);
            (await repo.HasAnyPinsAsync(userId, tenantId)).Should().BeTrue();

            var workspacesResult = await CreateWorkspacesQueryHandler(verifyDb, currentUser)
                .Handle(new GetAuthorizedWorkspacesQuery(), CancellationToken.None);
            workspacesResult.IsSuccess.Should().BeTrue();
            workspacesResult
                .Value.Single(w => w.WorkspaceKey == "user")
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

        // 3. Unpin the last active workspace ("user") -> all pins are now soft-deleted
        await using (var db = CreateDbContext(options, currentUser))
        {
            var handler = CreateToggleHandler(db, currentUser);
            var unpinUser = await handler.Handle(
                new ToggleWorkspacePinCommand("user"),
                CancellationToken.None
            );

            unpinUser.IsSuccess.Should().BeTrue();
            unpinUser.Value.IsPinned.Should().BeFalse();
            unpinUser.Value.PinSortOrder.Should().BeNull();
        }

        await using (var verifyDb = CreateDbContext(options, currentUser))
        {
            var repo = new UserWorkspacePinRepository(verifyDb);

            (await repo.GetByUserIdAsync(userId, tenantId)).Should().BeEmpty();
            (await repo.GetAsync(userId, tenantId, userWs.Id)).Should().BeNull();
            (await repo.GetAsync(userId, tenantId, crmWs.Id)).Should().BeNull();

            // HasAnyPinsAsync must STILL return true so explicit unpin history is preserved
            (await repo.HasAnyPinsAsync(userId, tenantId))
                .Should()
                .BeTrue();

            // GetNextSortOrderAsync ignores all deleted pins -> starts cleanly back at 0
            (await repo.GetNextSortOrderAsync(userId, tenantId))
                .Should()
                .Be(0);
            (await repo.GetByUserIdAsync(userId, tenantId)).Should().BeEmpty();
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
            var repo = new UserWorkspacePinRepository(verifyDb);
            var activePins = await repo.GetByUserIdAsync(userId, tenantId);
            var reactivated = activePins.Should().ContainSingle().Subject;

            reactivated.WorkspaceId.Should().Be(crmWs.Id);
            reactivated.IsDeleted.Should().BeFalse();
            reactivated.DeletedAt.Should().BeNull();
            reactivated.DeletedBy.Should().BeNull();
            reactivated.SortOrder.Should().Be(0);
            reactivated.ModifiedAt.Should().NotBeNull();
            reactivated.ModifiedBy.Should().Be(userId);

            // Confirm row was reactivated in place (no duplicate rows created)
            var totalRowsForCrm = await verifyDb
                .UserWorkspacePins.AsNoTracking()
                .CountAsync(p =>
                    p.UserId == userId && p.TenantId == tenantId && p.WorkspaceId == crmWs.Id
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

        var userId = Guid.NewGuid();
        var userWs = CreateWorkspace("user", WorkspaceType.User, WorkspaceContextScope.Both, 0);
        var currentUser = CreateCurrentUser(userId, tenantId: null, isSuperUser: true);

        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;

        await using (var seedDb = CreateDbContext(options, currentUser))
        {
            await seedDb.Database.EnsureCreatedAsync();
            seedDb.Users.Add(
                new global::Identity.Domain.Entities.User
                {
                    Id = userId,
                    TenantId = null,
                    Username = "platform_super",
                    Email = "super@scripe.test",
                    PasswordHash = "HASH",
                    IsActive = true,
                    IsSuperUser = true,
                }
            );
            seedDb.Workspaces.Add(userWs);
            await seedDb.SaveChangesAsync();
        }

        await using (var db = CreateDbContext(options, currentUser))
        {
            var handler = CreateToggleHandler(db, currentUser);
            // Fresh platform user starts with zero pins -> first toggle pins "user" explicitly
            var pinRes = await handler.Handle(
                new ToggleWorkspacePinCommand("user"),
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
                new ToggleWorkspacePinCommand("user"),
                CancellationToken.None
            );
            unpinRes.IsSuccess.Should().BeTrue();
            unpinRes.Value.IsPinned.Should().BeFalse();
            unpinRes.Value.PinSortOrder.Should().BeNull();
        }

        await using (var verifyDb = CreateDbContext(options, currentUser))
        {
            var repo = new UserWorkspacePinRepository(verifyDb);
            (await repo.GetByUserIdAsync(userId, null)).Should().BeEmpty();
            (await repo.GetAsync(userId, null, userWs.Id)).Should().BeNull();
            (await repo.HasAnyPinsAsync(userId, null)).Should().BeTrue();
            (await repo.GetNextSortOrderAsync(userId, null)).Should().Be(0);
            var marker = await repo.GetIncludingDeletedAsync(userId, null, userWs.Id);
            marker.Should().NotBeNull();
            marker!.IsDeleted.Should().BeTrue();
            marker.DeletedBy.Should().Be(userId);
        }

        await using (var db = CreateDbContext(options, currentUser))
        {
            var handler = CreateToggleHandler(db, currentUser);
            var repinRes = await handler.Handle(
                new ToggleWorkspacePinCommand("user"),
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
                new ToggleWorkspacePinCommand("user"),
                CancellationToken.None
            );
            unpinAgain.IsSuccess.Should().BeTrue();
            unpinAgain.Value.IsPinned.Should().BeFalse();
        }

        await using (var db = CreateDbContext(options, currentUser))
        {
            var handler = CreateToggleHandler(db, currentUser);
            var repinAgain = await handler.Handle(
                new ToggleWorkspacePinCommand("user"),
                CancellationToken.None
            );
            repinAgain.IsSuccess.Should().BeTrue();
            repinAgain.Value.IsPinned.Should().BeTrue();
            repinAgain.Value.PinSortOrder.Should().Be(0);
        }

        await using (var verifyDb = CreateDbContext(options, currentUser))
        {
            var repo = new UserWorkspacePinRepository(verifyDb);
            var active = await repo.GetByUserIdAsync(userId, null);
            var pin = active.Should().ContainSingle().Subject;
            pin.IsDeleted.Should().BeFalse();
            pin.DeletedAt.Should().BeNull();
            pin.DeletedBy.Should().BeNull();
            pin.ModifiedAt.Should().NotBeNull();
        }
    }

    private static async Task SeedTenantUserAndWorkspacesAsync(
        DbContextOptions<SqlServerIdentityDbContext> options,
        ICurrentUser currentUser,
        Guid tenantId,
        Guid userId,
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
        seedDb.Users.Add(
            new global::Identity.Domain.Entities.User
            {
                Id = userId,
                TenantId = tenantId,
                Username = "ahly_admin",
                Email = "admin@ahly.test",
                PasswordHash = "HASH",
                IsActive = true,
                IsSuperUser = true,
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
            new UserWorkspacePinRepository(db),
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
            new UserWorkspacePinRepository(db)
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
            new UserRepository(db, currentUser),
            new WorkspaceRepository(db),
            currentUser,
            featureChecker,
            idEncryption,
            new UserWorkspacePinRepository(db)
        );
    }

    private static ICurrentUser CreateCurrentUser(Guid userId, Guid? tenantId, bool isSuperUser)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(userId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.ContextTenantId.Returns(tenantId);
        currentUser.ClaimTenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.IsSuperUser.Returns(isSuperUser);
        currentUser.IsSystemProtectedUser.Returns(isSuperUser);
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
