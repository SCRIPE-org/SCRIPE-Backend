using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Admin;
using Identity.Application.Commands.Role;
using Identity.Application.Commands.Tenant;
using Identity.Application.Commands.UserGroup;
using Identity.Application.DTOs.Role;
using Identity.Domain.Interfaces;
using NSubstitute;
using AdminEntity = Identity.Domain.Entities.Admin;
using TenantEntity = Identity.Domain.Entities.Tenant;

namespace Identity.Application.Tests;

/// <summary>
/// Regression tests verifying security-first scope ordering before RowVersion/state checks,
/// UpdateAdmin guardian/cache/audit enforcement, BulkDeleteAdmins tenant scoping,
/// RemoveRoleFromAdmin non-empty TenantId fail-closed handling, and fail-closed bulk ID resolution.
/// </summary>
public sealed class AdminAndTenantSecurityOrderingTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid AdminId = Guid.Parse("11111111-1111-1111-1111-111111111111");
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
    public async Task UpdateAdmin_CrossTenantCallerWithStaleRowVersion_ReturnsNotFoundBeforeConflict()
    {
        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo
            .GetWithRolesAsync(AdminId, Arg.Any<CancellationToken>())
            .Returns(
                WithRowVersion(
                    new AdminEntity
                    {
                        Id = AdminId,
                        TenantId = TenantB,
                        Username = "b-admin",
                        Email = "b@test.local",
                    },
                    [1, 2, 3, 4]
                )
            );
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-admin").Returns(AdminId);
        var scope = Substitute.For<IDataScopeService>();
        scope
            .GetAccessibleTenantIdsAsync("admins.update", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var handler = new UpdateAdminCommandHandler(
            adminRepo,
            enc,
            Substitute.For<IIdentityUnitOfWork>(),
            scope,
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new UpdateAdminCommand("enc-admin", "X", null, null, null, null, null)
            {
                RowVersion = [9, 9, 9, 9],
            },
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task UpdateAdmin_BlocksProtectedDeactivation_AndInvalidatesCacheOnNormalDeactivation()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-admin").Returns(AdminId);
        var scope = Substitute.For<IDataScopeService>();
        scope
            .GetAccessibleTenantIdsAsync("admins.update", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
        var audit = Substitute.For<IAuditService>();
        var permCache = Substitute.For<IAdminPermissionCache>();
        var uow = Substitute.For<IIdentityUnitOfWork>();

        var protectedRepo = Substitute.For<IAdminRepository>();
        protectedRepo
            .GetWithRolesAsync(AdminId, Arg.Any<CancellationToken>())
            .Returns(
                new AdminEntity
                {
                    Id = AdminId,
                    TenantId = TenantA,
                    Username = "sa",
                    Email = "sa@test.local",
                    IsProtected = true,
                    IsActive = true,
                }
            );
        var protectedHandler = new UpdateAdminCommandHandler(
            protectedRepo,
            enc,
            uow,
            scope,
            CreateLocalizer(),
            audit,
            permCache
        );

        var blocked = await protectedHandler.Handle(
            new UpdateAdminCommand("enc-admin", null, null, null, null, null, IsActive: false),
            CancellationToken.None
        );
        blocked.IsFailure.Should().BeTrue();
        blocked.Error.Code.Should().Be(ErrorCodes.AdminProtected);
        await audit
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.GuardianAdminDeactivateBlocked,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );

        var normalRepo = Substitute.For<IAdminRepository>();
        normalRepo
            .GetWithRolesAsync(AdminId, Arg.Any<CancellationToken>())
            .Returns(
                new AdminEntity
                {
                    Id = AdminId,
                    TenantId = TenantA,
                    Username = "u1",
                    Email = "u1@test.local",
                    IsProtected = false,
                    IsActive = true,
                }
            );
        var normalHandler = new UpdateAdminCommandHandler(
            normalRepo,
            enc,
            uow,
            scope,
            CreateLocalizer(),
            audit,
            permCache
        );
        var ok = await normalHandler.Handle(
            new UpdateAdminCommand("enc-admin", null, null, null, null, null, IsActive: false),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        permCache.Received(1).InvalidateAdmin(AdminId);
        await audit
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.AdminStatusChanged,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task SetAdminActive_AndResetAdminMfa_EnforceDataScopeBeforeRowVersionOrState()
    {
        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo
            .GetWithRolesAsync(AdminId, Arg.Any<CancellationToken>())
            .Returns(
                WithRowVersion(
                    new AdminEntity
                    {
                        Id = AdminId,
                        TenantId = TenantB,
                        Username = "b",
                        Email = "b@test.local",
                        IsAccountActivated = true,
                    },
                    [1, 2, 3, 4]
                )
            );
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-admin").Returns(AdminId);
        var scope = Substitute.For<IDataScopeService>();
        scope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var setActiveHandler = new SetAdminActiveCommandHandler(
            adminRepo,
            enc,
            Substitute.For<IIdentityUnitOfWork>(),
            scope,
            Substitute.For<IAuditService>(),
            Substitute.For<IAdminPermissionCache>(),
            CreateLocalizer()
        );
        var activeRes = await setActiveHandler.Handle(
            new SetAdminActiveCommand("enc-admin", false) { RowVersion = [9, 9, 9, 9] },
            CancellationToken.None
        );
        activeRes.IsFailure.Should().BeTrue();
        activeRes.Error.Code.Should().Be(ErrorCodes.NotFound);

        var caller = Substitute.For<ICurrentUser>();
        caller.Id.Returns(Guid.NewGuid());
        caller.IsImpersonating.Returns(false);
        var resetMfaHandler = new ResetAdminMfaCommandHandler(
            adminRepo,
            enc,
            scope,
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IAccountRevocationCache>(),
            Substitute.For<IAuditHubSubscriptionRegistry>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            Substitute.For<IEmailSender>(),
            caller,
            CreateLocalizer(),
            Substitute.For<Microsoft.Extensions.Logging.ILogger<ResetAdminMfaCommandHandler>>()
        );
        var resetMfaRes = await resetMfaHandler.Handle(
            new ResetAdminMfaCommand("enc-admin", "Scope check"),
            CancellationToken.None
        );
        resetMfaRes.IsFailure.Should().BeTrue();
        resetMfaRes.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task RemoveRoleFromAdmin_MalformedNonEmptyTenantId_FailsClosedWithInvalidId()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-admin").Returns(AdminId);
        enc.TryDecrypt("enc-role").Returns(RoleId);
        enc.TryDecrypt("corrupted-tenant").Returns((Guid?)null);

        var handler = new RemoveRoleFromAdminCommandHandler(
            Substitute.For<IAdminRepository>(),
            Substitute.For<IRoleRepository>(),
            enc,
            Substitute.For<ICurrentUser>(),
            Substitute.For<IDataScopeService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<Identity.Application.Services.IRoleAuditService>(),
            Substitute.For<IAdminPermissionCache>(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new RemoveRoleFromAdminCommand("enc-admin", "enc-role", "corrupted-tenant"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task BulkDeleteAdmins_HonorsExplicitTenantId_AndRejectsInvalidOrOutOfScopeTenant()
    {
        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo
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
            .GetAccessibleTenantIdsAsync("admins.delete", Arg.Any<CancellationToken>())
            .Returns([TenantA, TenantB]);
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-tenant-a").Returns(TenantA);
        enc.TryDecrypt("bad-tenant").Returns((Guid?)null);

        var handler = new BulkDeleteAdminsCommandHandler(
            adminRepo,
            Substitute.For<IAuditService>(),
            Substitute.For<IAdminPermissionCache>(),
            scope,
            enc,
            CreateLocalizer()
        );

        var bad = await handler.Handle(
            new BulkDeleteAdminsCommand(TenantId: "bad-tenant"),
            CancellationToken.None
        );
        bad.IsFailure.Should().BeTrue();
        bad.Error.Code.Should().Be(ErrorCodes.InvalidId);

        var ok = await handler.Handle(
            new BulkDeleteAdminsCommand(TenantId: "enc-tenant-a"),
            CancellationToken.None
        );
        ok.IsSuccess.Should().BeTrue();
        await adminRepo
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
            Substitute.For<IAdminPermissionCache>(),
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
        currentUser.IsSystemProtectedAdmin.Returns(true);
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
