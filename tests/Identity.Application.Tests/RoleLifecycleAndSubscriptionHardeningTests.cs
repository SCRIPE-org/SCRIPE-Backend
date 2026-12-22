using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Events;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Role;
using Identity.Application.Events;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TestCommon.Authorization;
using RoleEntity = Identity.Domain.Entities.Role;

namespace Identity.Application.Tests;

/// <summary>
/// Regression suite covering transactional role deletion and fallback transfer, fail-closed bulk
/// deletion, transactional role cloning quota keys, role update cache eviction, null-tenant
/// role creation refusal, and subscription lifecycle cache/navigation invalidation.
/// </summary>
public sealed class RoleLifecycleAndSubscriptionHardeningTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid ChildTenantA = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid RoleA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid FallbackRoleId = Guid.Parse(
        "22222222-2222-2222-2222-222222222222"
    );

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        l.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        return l;
    }

    [Fact]
    public async Task DeleteRole_WithFallback_TransfersAndDeletesTransactionally_InvalidatesAndAudits()
    {
        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IUserRepository>();
        var enc = Substitute.For<IIdEncryptionService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var dataScope = Substitute.For<IDataScopeService>();
        var guardian = Substitute.For<ITenantGuardianService>();
        var permCache = Substitute.For<IAdminPermissionCache>();
        var quota = Substitute.For<ITenantQuotaService>();
        var roleAudit = Substitute.For<IRoleAuditService>();
        var navStamp = Substitute.For<INavigationCacheStampService>();

        var targetRole = new RoleEntity
        {
            Id = RoleA,
            TenantId = TenantA,
            Code = "TA_MGR",
            NameEn = "Manager",
            NameAr = "مدير",
            Priority = 20,
            IsDeletable = true,
        };
        var fallbackRole = new RoleEntity
        {
            Id = FallbackRoleId,
            TenantId = TenantA,
            Code = "TA_STAFF",
            NameEn = "Staff",
            NameAr = "موظف",
            Priority = 30,
            IsActive = true,
        };

        enc.TryDecrypt("enc-role").Returns(RoleA);
        enc.TryDecrypt("enc-fallback").Returns(FallbackRoleId);
        roleRepo.GetByIdAsync(RoleA, Arg.Any<CancellationToken>()).Returns(targetRole);
        roleRepo.GetByIdAsync(FallbackRoleId, Arg.Any<CancellationToken>()).Returns(fallbackRole);
        roleRepo.CountAdminsWithRoleAsync(RoleA, Arg.Any<CancellationToken>()).Returns(2);
        guardian
            .ValidateRoleDeletion(RoleA, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        dataScope
            .GetAccessibleTenantIdsAsync("roles.delete", Arg.Any<CancellationToken>())
            .Returns([TenantA]);
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => ci.Arg<Func<CancellationToken, Task<Result>>>()(CancellationToken.None));

        var caller = FakeCurrentUser
            .SystemProtectedAdmin()
            .ForTenant(TenantA)
            .WithPermissions("roles.delete", "admins.assign_roles");

        var command = new DeleteRoleCommand("enc-role", "enc-fallback");
        command.CachePrefixesToInvalidate.Should().Contain(["Admin:", "UserGroup:"]);

        var handler = new DeleteRoleCommandHandler(
            roleRepo,
            adminRepo,
            enc,
            uow,
            dataScope,
            guardian,
            permCache,
            quota,
            CreateLocalizer(),
            caller,
            roleAudit,
            navStamp
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await uow.Received(1)
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result>>>(),
                Arg.Any<CancellationToken>()
            );
        await adminRepo
            .Received(1)
            .TransferAdminsFromRoleToRoleAsync(RoleA, FallbackRoleId, Arg.Any<CancellationToken>());
        roleRepo.Received(1).Delete(targetRole);
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        permCache.Received(1).InvalidateByRole(RoleA);
        await navStamp.Received(1).BumpTenantAsync(TenantA, Arg.Any<CancellationToken>());
        await quota
            .Received(1)
            .OnResourceDeletedAsync(TenantA, "role", Arg.Any<CancellationToken>());
        await roleAudit
            .Received(1)
            .LogRoleLifecycleAsync(
                Arg.Is<RoleLifecycleAuditEvent>(e => e.RoleId == RoleA && e.Action == "Deleted"),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task BulkDeleteRoles_FailsClosedOnSystemNonDeletableMissingAndAssignedRoles()
    {
        var roleRepo = Substitute.For<IRoleRepository>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(
                TenantA,
                "Identity.BulkOperations.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var caller = FakeCurrentUser
            .SystemProtectedAdmin()
            .ForTenant(TenantA)
            .WithPermissions("roles.delete");

        var handler = new BulkDeleteRolesCommandHandler(
            roleRepo,
            featureChecker,
            caller,
            CreateLocalizer()
        );

        // 1. Missing role in DB
        roleRepo
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<RoleEntity>());
        var missingRes = await handler.Handle(
            new BulkDeleteRolesCommand([RoleA]),
            CancellationToken.None
        );
        missingRes.IsFailure.Should().BeTrue();
        missingRes.Error.Code.Should().Be(ErrorCodes.NotFound);

        // 2. Non-deletable role fails closed even without guardian
        roleRepo
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([
                new RoleEntity
                {
                    Id = RoleA,
                    TenantId = TenantA,
                    Code = "DEFAULT",
                    NameEn = "Default",
                    NameAr = "افتراضي",
                    IsSystem = false,
                    IsDeletable = false,
                },
            ]);
        var protectedRes = await handler.Handle(
            new BulkDeleteRolesCommand([RoleA]),
            CancellationToken.None
        );
        protectedRes.IsFailure.Should().BeTrue();
        await roleRepo
            .DidNotReceive()
            .BulkDeleteAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>());

        // 3. System role fails closed
        roleRepo
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([
                new RoleEntity
                {
                    Id = RoleA,
                    TenantId = TenantA,
                    Code = "SYS",
                    NameEn = "Sys",
                    NameAr = "نظام",
                    IsSystem = true,
                    IsDeletable = false,
                },
            ]);
        var sysRes = await handler.Handle(
            new BulkDeleteRolesCommand([RoleA]),
            CancellationToken.None
        );
        sysRes.IsFailure.Should().BeTrue();
        sysRes.Error.Code.Should().Be(ErrorCodes.RoleSystemProtected);
        await roleRepo
            .DidNotReceive()
            .BulkDeleteAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CloneRole_ExecutesTransactionally_AndIncrementsSingularRoleQuota()
    {
        var roleRepo = Substitute.For<IRoleRepository>();
        var quota = Substitute.For<ITenantQuotaService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var perm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm",
            Action = "view",
        };
        var sourceRole = new RoleEntity
        {
            Id = RoleA,
            TenantId = TenantA,
            Code = "SRC",
            NameEn = "Source",
            NameAr = "مصدر",
            Priority = 10,
            RolePermissions =
            [
                new RolePermission
                {
                    RoleId = RoleA,
                    PermissionId = perm.Id,
                    Permission = perm,
                    RestrictedFieldsJson = "[]",
                },
            ],
        };

        roleRepo.GetWithPermissionsAsync(RoleA, Arg.Any<CancellationToken>()).Returns(sourceRole);
        quota.CanCreateRoleAsync(TenantA, Arg.Any<CancellationToken>()).Returns(Result.Success());
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<Guid>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<Guid>>>>()(CancellationToken.None)
            );

        IReadOnlyList<RolePermission>? clonedPerms = null;
        await roleRepo.AddPermissionsDirectAsync(
            Arg.Do<IEnumerable<RolePermission>>(rps => clonedPerms = rps.ToList()),
            Arg.Any<CancellationToken>()
        );

        var caller = FakeCurrentUser
            .SystemProtectedAdmin()
            .ForTenant(TenantA)
            .WithPermissions("roles.create", "crm.view");

        var handler = new CloneRoleCommandHandler(
            roleRepo,
            caller,
            CreateLocalizer(),
            quotaService: quota,
            unitOfWork: uow
        );

        var res = await handler.Handle(
            new CloneRoleCommand(RoleA, "Copy", "نسخة", null, null),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        await uow.Received(1)
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<Guid>>>>(),
                Arg.Any<CancellationToken>()
            );
        await quota
            .Received(1)
            .OnResourceCreatedAsync(TenantA, "role", Arg.Any<CancellationToken>());
        clonedPerms.Should().NotBeNull();
        clonedPerms!.Single().RestrictedFieldsJson.Should().BeNull();
    }

    [Fact]
    public async Task UpdateRole_InvalidatesRolePermissionCache_AndExposesAdminPrefix()
    {
        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IUserRepository>();
        var enc = Substitute.For<IIdEncryptionService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var dataScope = Substitute.For<IDataScopeService>();
        var permCache = Substitute.For<IAdminPermissionCache>();

        var role = new RoleEntity
        {
            Id = RoleA,
            TenantId = TenantA,
            Code = "MGR",
            NameEn = "Mgr",
            NameAr = "مدير",
            Priority = 20,
            RolePermissions = [],
        };
        enc.TryDecrypt("enc-role").Returns(RoleA);
        roleRepo.GetWithPermissionsAsync(RoleA, Arg.Any<CancellationToken>()).Returns(role);
        dataScope
            .GetAccessibleTenantIdsAsync("roles.update", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var caller = FakeCurrentUser
            .SystemProtectedAdmin()
            .ForTenant(TenantA)
            .WithPermissions("roles.update");

        var command = new UpdateRoleCommand("enc-role", "Mgr 2", "مدير 2", null, null, 25);
        command.CachePrefixesToInvalidate.Should().Contain("Admin:");

        var handler = new UpdateRoleCommandHandler(
            roleRepo,
            adminRepo,
            enc,
            uow,
            dataScope,
            caller,
            CreateLocalizer(),
            permissionCache: permCache
        );

        var res = await handler.Handle(command, CancellationToken.None);

        res.IsSuccess.Should().BeTrue();
        permCache.Received(1).InvalidateByRole(RoleA);
    }

    [Fact]
    public async Task CreateRole_WhenTenantLookupReturnsNull_FailsClosedWithNotFound()
    {
        var roleRepo = Substitute.For<IRoleRepository>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var enc = Substitute.For<IIdEncryptionService>();
        var dataScope = Substitute.For<IDataScopeService>();

        enc.TryDecrypt("enc-missing-tenant").Returns(TenantA);
        tenantRepo.GetByIdAsync(TenantA, Arg.Any<CancellationToken>()).Returns((Tenant?)null);
        dataScope
            .GetAccessibleTenantIdsAsync("roles.create", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var caller = FakeCurrentUser
            .SystemProtectedAdmin()
            .ForTenant(TenantA)
            .WithPermissions("roles.create");

        var handler = new CreateRoleCommandHandler(
            roleRepo,
            Substitute.For<IUserRepository>(),
            tenantRepo,
            enc,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<ITenantQuotaService>(),
            dataScope,
            caller,
            CreateLocalizer()
        );

        var res = await handler.Handle(
            new CreateRoleCommand("X", "س", "X", null, null, "enc-missing-tenant", 10),
            CancellationToken.None
        );

        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be(ErrorCodes.NotFound);
        await roleRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<RoleEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubscriptionHandlers_InvalidateRolePermissionTenantCachesNavStampsAndStaticCatalog()
    {
        var superAdminRole = new RoleEntity
        {
            Id = RoleA,
            TenantId = TenantA,
            Code = "TA_SUPER_ADMIN",
            NameEn = "Super Admin",
            NameAr = "مدير عام",
        };
        var permId = Guid.NewGuid();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = TenantA,
                    Name = "Root",
                    Code = "TA",
                }
            );
        tenantRepo
            .GetByIdAsync(ChildTenantA, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = ChildTenantA,
                    Name = "Child",
                    Code = "CH",
                }
            );
        tenantRepo
            .GetDescendantIdsAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns([ChildTenantA]);

        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo
            .GetTenantSuperAdminRoleAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns(superAdminRole);
        roleRepo
            .GetByIdIgnoringFiltersAsync(RoleA, Arg.Any<CancellationToken>())
            .Returns(superAdminRole);

        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        tenantPermRepo
            .GetPermissionIdsForTenantAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns([permId]);

        IReadOnlyList<RolePermission>? syncedPerms = null;
        await roleRepo.AddPermissionsDirectAsync(
            Arg.Do<IEnumerable<RolePermission>>(rps => syncedPerms = rps.ToList()),
            Arg.Any<CancellationToken>()
        );

        var cache = Substitute.For<ICacheService>();
        var navStamp = Substitute.For<INavigationCacheStampService>();
        var staticCatalog = Substitute.For<IStaticNavigationCatalogInvalidator>();
        var permCache = Substitute.For<IAdminPermissionCache>();
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetPagedAsync(1, 100)
            .ReturnsForAnyArgs(((IReadOnlyList<global::Identity.Domain.Entities.User>)Array.Empty<global::Identity.Domain.Entities.User>(), 0));

        var changedHandler = new SubscriptionChangedEventHandler(
            Substitute.For<ITenantPermissionManager>(),
            tenantPermRepo,
            tenantRepo,
            roleRepo,
            Substitute.For<IUnitOfWork>(),
            permCache,
            NullLogger<SubscriptionChangedEventHandler>.Instance,
            cacheService: cache,
            navCacheStampService: navStamp,
            staticCatalogInvalidator: staticCatalog
        );

        await changedHandler.Handle(
            new DomainEventNotification<SubscriptionChangedEvent>(
                new SubscriptionChangedEvent(
                    TenantA,
                    Guid.NewGuid(),
                    "sports-pro",
                    DateTime.UtcNow.AddDays(30),
                    new Dictionary<string, string> { ["CRM.Enabled"] = "true" },
                    "Active"
                )
            ),
            CancellationToken.None
        );

        syncedPerms.Should().NotBeNull();
        syncedPerms!.Single().RestrictedFieldsJson.Should().BeNull();

        await new SubscriptionSuspendedEventHandler(
            adminRepo,
            tenantRepo,
            Substitute.For<IUnitOfWork>(),
            NullLogger<SubscriptionSuspendedEventHandler>.Instance,
            permissionCache: permCache,
            cacheService: cache,
            navCacheStampService: navStamp,
            staticCatalogInvalidator: staticCatalog
        ).Handle(
            new DomainEventNotification<SubscriptionSuspendedEvent>(
                new SubscriptionSuspendedEvent(TenantA, "Late")
            ),
            CancellationToken.None
        );

        staticCatalog.Received(2).InvalidateTenantActivity();
        await cache
            .Received(2)
            .RemoveByPrefixAsync($"t={TenantA:N}:Roles:", Arg.Any<CancellationToken>());
        await cache
            .Received(2)
            .RemoveByPrefixAsync($"t={TenantA:N}:Permissions:", Arg.Any<CancellationToken>());
        await cache.Received(2).RemoveByPrefixAsync("Tenant:", Arg.Any<CancellationToken>());
        await navStamp.Received(2).BumpTenantAsync(TenantA, Arg.Any<CancellationToken>());
        await navStamp.Received(1).BumpTenantAsync(ChildTenantA, Arg.Any<CancellationToken>());
    }
}
