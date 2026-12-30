using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Role;
using Identity.Application.Commands.Tenant;
using Identity.Application.Commands.User;
using Identity.Application.Commands.UserGroup;
using Identity.Application.DTOs.Role;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using TenantEntity = Identity.Domain.Entities.Tenant;

namespace Identity.Application.Tests;

/// <summary>
/// Regression tests verifying security-first scope ordering before RowVersion/state checks,
/// UpdateUser guardian/cache/audit enforcement, BulkDeleteUsers tenant scoping,
/// RemoveRoleFromUser non-empty TenantId fail-closed handling, and fail-closed bulk ID resolution.
/// </summary>
public sealed class UserAndTenantSecurityOrderingTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid RoleId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        l.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        return l;
    }

    private static TEntity WithRowVersion<TEntity>(TEntity entity, byte[] version)
    {
        typeof(TEntity).GetProperty("RowVersion")!.SetValue(entity, version);
        return entity;
    }

    [Fact]
    public async Task UpdateUser_CrossTenantCallerWithStaleRowVersion_ReturnsNotFoundBeforeConflict()
    {
        var userRepo = Substitute.For<IUserRepository>();
        userRepo
            .GetWithRolesAsync(UserId, Arg.Any<CancellationToken>())
            .Returns(
                WithRowVersion(
                    new User
                    {
                        Id = UserId,
                        TenantId = TenantB,
                        Username = "b-user",
                        Email = "b@test.local",
                    },
                    [1, 2, 3, 4]
                )
            );
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-user").Returns(UserId);
        var scope = Substitute.For<IDataScopeService>();
        scope
            .GetAccessibleTenantIdsAsync("users.update", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var handler = new UpdateUserCommandHandler(
            userRepo,
            enc,
            Substitute.For<IIdentityUnitOfWork>(),
            scope,
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new UpdateUserCommand("enc-user", "X", null, null, null, null, null)
            {
                RowVersion = [9, 9, 9, 9],
            },
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task UpdateUser_BlocksProtectedDeactivation_AndInvalidatesCacheOnNormalDeactivation()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-user").Returns(UserId);
        var scope = Substitute.For<IDataScopeService>();
        scope
            .GetAccessibleTenantIdsAsync("users.update", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
        var audit = Substitute.For<IAuditService>();
        var permCache = Substitute.For<IUserPermissionCache>();
        var uow = Substitute.For<IIdentityUnitOfWork>();

        var protectedRepo = Substitute.For<IUserRepository>();
        protectedRepo
            .GetWithRolesAsync(UserId, Arg.Any<CancellationToken>())
            .Returns(
                new User
                {
                    Id = UserId,
                    TenantId = TenantA,
                    Username = "sa",
                    Email = "sa@test.local",
                    IsProtected = true,
                    IsActive = true,
                }
            );
        var protectedHandler = new UpdateUserCommandHandler(
            protectedRepo,
            enc,
            uow,
            scope,
            CreateLocalizer(),
            audit,
            permCache
        );

        var blocked = await protectedHandler.Handle(
            new UpdateUserCommand("enc-user", null, null, null, null, null, IsActive: false),
            CancellationToken.None
        );
        blocked.IsFailure.Should().BeTrue();
        blocked.Error.Code.Should().Be(ErrorCodes.UserProtected);
        await audit
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.GuardianUserDeactivateBlocked,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );

        var normalRepo = Substitute.For<IUserRepository>();
        normalRepo
            .GetWithRolesAsync(UserId, Arg.Any<CancellationToken>())
            .Returns(
                new User
                {
                    Id = UserId,
                    TenantId = TenantA,
                    Username = "u1",
                    Email = "u1@test.local",
                    IsProtected = false,
                    IsActive = true,
                }
            );
        var normalHandler = new UpdateUserCommandHandler(
            normalRepo,
            enc,
            uow,
            scope,
            CreateLocalizer(),
            audit,
            permCache
        );
        var ok = await normalHandler.Handle(
            new UpdateUserCommand("enc-user", null, null, null, null, null, IsActive: false),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        permCache.Received(1).InvalidateUser(UserId);
        await audit
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.UserStatusChanged,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task SetUserActive_AndResetUserMfa_EnforceDataScopeBeforeRowVersionOrState()
    {
        var userRepo = Substitute.For<IUserRepository>();
        userRepo
            .GetWithRolesAsync(UserId, Arg.Any<CancellationToken>())
            .Returns(
                WithRowVersion(
                    new User
                    {
                        Id = UserId,
                        TenantId = TenantB,
                        Username = "b",
                        Email = "b@test.local",
                        IsAccountActivated = true,
                    },
                    [1, 2, 3, 4]
                )
            );
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-user").Returns(UserId);
        var scope = Substitute.For<IDataScopeService>();
        scope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var setActiveHandler = new SetUserActiveCommandHandler(
            userRepo,
            enc,
            Substitute.For<IIdentityUnitOfWork>(),
            scope,
            Substitute.For<IAuditService>(),
            Substitute.For<IUserPermissionCache>(),
            CreateLocalizer()
        );
        var activeRes = await setActiveHandler.Handle(
            new SetUserActiveCommand("enc-user", false) { RowVersion = [9, 9, 9, 9] },
            CancellationToken.None
        );
        activeRes.IsFailure.Should().BeTrue();
        activeRes.Error.Code.Should().Be(ErrorCodes.NotFound);

        var caller = Substitute.For<ICurrentUser>();
        caller.Id.Returns(Guid.NewGuid());
        caller.IsImpersonating.Returns(false);
        var resetMfaHandler = new ResetUserMfaCommandHandler(
            userRepo,
            enc,
            scope,
            Substitute.For<IUserSecurityService>(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IAccountRevocationCache>(),
            Substitute.For<IAuditHubSubscriptionRegistry>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            Substitute.For<IEmailSender>(),
            caller,
            CreateLocalizer(),
            Substitute.For<Microsoft.Extensions.Logging.ILogger<ResetUserMfaCommandHandler>>()
        );
        var resetMfaRes = await resetMfaHandler.Handle(
            new ResetUserMfaCommand("enc-user", "Scope check"),
            CancellationToken.None
        );
        resetMfaRes.IsFailure.Should().BeTrue();
        resetMfaRes.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task RemoveRoleFromUser_MalformedNonEmptyTenantId_FailsClosedWithInvalidId()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-user").Returns(UserId);
        enc.TryDecrypt("enc-role").Returns(RoleId);
        enc.TryDecrypt("corrupted-tenant").Returns((Guid?)null);

        var handler = new RemoveRoleFromUserCommandHandler(
            Substitute.For<IUserRepository>(),
            Substitute.For<IRoleRepository>(),
            enc,
            Substitute.For<ICurrentUser>(),
            Substitute.For<IDataScopeService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<Identity.Application.Services.IRoleAuditService>(),
            Substitute.For<IUserPermissionCache>(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new RemoveRoleFromUserCommand("enc-user", "enc-role", "corrupted-tenant"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task BulkDeleteUsers_HonorsExplicitTenantId_AndRejectsInvalidOrOutOfScopeTenant()
    {
        var userRepo = Substitute.For<IUserRepository>();
        userRepo
            .BulkDeleteAsync(
                Arg.Any<IEnumerable<Guid>?>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(3);
        var scope = Substitute.For<IDataScopeService>();
        scope
            .GetAccessibleTenantIdsAsync("users.delete", Arg.Any<CancellationToken>())
            .Returns([TenantA, TenantB]);
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-tenant-a").Returns(TenantA);
        enc.TryDecrypt("bad-tenant").Returns((Guid?)null);

        var handler = new BulkDeleteUsersCommandHandler(
            userRepo,
            Substitute.For<IAuditService>(),
            Substitute.For<IUserPermissionCache>(),
            scope,
            enc,
            CreateLocalizer()
        );

        var bad = await handler.Handle(
            new BulkDeleteUsersCommand(TenantId: "bad-tenant"),
            CancellationToken.None
        );
        bad.IsFailure.Should().BeTrue();
        bad.Error.Code.Should().Be(ErrorCodes.InvalidId);

        var ok = await handler.Handle(
            new BulkDeleteUsersCommand(TenantId: "enc-tenant-a"),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        await userRepo
            .Received(1)
            .BulkDeleteAsync(
                Arg.Is<IEnumerable<Guid>?>(x => x == null),
                Arg.Is<string?>(x => x == null),
                Arg.Is<bool?>(x => x == null),
                Arg.Is<IReadOnlyList<Guid>?>(ids =>
                    ids != null && ids.Count == 1 && ids[0] == TenantA
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task UpdateTenantPermissions_FailsClosedOnBadPermissionId_AndChecksScopeBeforeRowVersion()
    {
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(TenantB, Arg.Any<CancellationToken>())
            .Returns(
                WithRowVersion(
                    new TenantEntity
                    {
                        Id = TenantB,
                        Name = "B",
                        Code = "B",
                    },
                    [1, 2, 3, 4]
                )
            );
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-tenant-b").Returns(TenantB);
        enc.TryDecrypt("bad-perm").Returns((Guid?)null);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.update").Returns(true);
        currentUser.CanAccessTenant(TenantB).Returns(true);

        var scope = Substitute.For<IDataScopeService>();
        scope
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var handler = new UpdateTenantPermissionsCommandHandler(
            tenantRepo,
            Substitute.For<IPermissionRepository>(),
            Substitute.For<ITenantPermissionRepository>(),
            Substitute.For<IRolePermissionRepository>(),
            enc,
            Substitute.For<IIdentityUnitOfWork>(),
            scope,
            currentUser,
            Substitute.For<IAuditService>(),
            Substitute.For<IUserPermissionCache>(),
            Substitute.For<AstraFlow.Mediator.IPublisher>(),
            CreateLocalizer()
        );

        var outOfScope = await handler.Handle(
            new UpdateTenantPermissionsCommand("enc-tenant-b", []) { RowVersion = [9, 9, 9, 9] },
            CancellationToken.None
        );
        outOfScope.IsFailure.Should().BeTrue();
        outOfScope.Error.Code.Should().Be(ErrorCodes.Forbidden);

        scope
            .GetAccessibleTenantIdsAsync("tenants.update", Arg.Any<CancellationToken>())
            .Returns([TenantB]);
        var badPerm = await handler.Handle(
            new UpdateTenantPermissionsCommand("enc-tenant-b", ["bad-perm"]),
            CancellationToken.None
        );
        badPerm.IsFailure.Should().BeTrue();
        badPerm.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task BulkDeleteAllRoles_DecryptsEncryptedTenantFilter()
    {
        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                TenantA,
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<Identity.Domain.Entities.Role>(), 0));

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsSystemProtectedUser.Returns(true);
        currentUser.HasPermissionForTenant("roles.delete", TenantA).Returns(true);
        var scope = Substitute.For<IDataScopeService>();
        scope
            .GetAccessibleTenantIdsAsync("roles.delete", Arg.Any<CancellationToken>())
            .Returns([TenantA]);
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-tenant-a").Returns(TenantA);

        var handler = new BulkDeleteAllRolesCommandHandler(
            roleRepo,
            currentUser,
            Substitute.For<IFeatureChecker>(),
            CreateLocalizer(),
            scope,
            idEncryption: enc
        );

        var res = await handler.Handle(
            new BulkDeleteAllRolesCommand(new BulkRolesFilterRequest(TenantId: "enc-tenant-a")),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeTrue();
    }
}
