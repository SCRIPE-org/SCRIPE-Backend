using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Role;
using Identity.Application.Commands.UserGroup;
using Identity.Application.Tests.TestSupport;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence.Repositories;
using NSubstitute;
using AdminEntity = Identity.Domain.Entities.User;
using RoleEntity = Identity.Domain.Entities.Role;
using TenantEntity = Identity.Domain.Entities.Tenant;
using UserGroupEntity = Identity.Domain.Entities.UserGroup;

namespace Identity.Application.Tests;

/// <summary>
/// Regression suite for fail-closed role priority enforcement, cloning overflow protection,
/// validator bounds, soft-deleted restriction filtering, and UserGroupRepository.GetGroupsForAdminAsync.
/// </summary>
public sealed class RolePriorityAndUserGroupSelfEvasionTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid CallerId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        l.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        return l;
    }

    private static IIdEncryptionService CreateEncryption(Guid? mappedGuid = null)
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt(TenantA.ToString()).Returns(TenantA);
        enc.TryDecrypt(TenantB.ToString()).Returns(TenantB);
        if (mappedGuid.HasValue)
            enc.TryDecrypt(mappedGuid.Value.ToString()).Returns(mappedGuid.Value);
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString());
        return enc;
    }

    private static AdminEntity AdminWithRoles(params UserRole[] roles)
    {
        var admin = new AdminEntity
        {
            Id = CallerId,
            TenantId = TenantA,
            Username = "caller",
            Email = "caller@example.test",
        };
        foreach (var r in roles)
            admin.UserRoles.Add(r);
        return admin;
    }

    [Fact]
    public void Validators_RejectNegativePriority_AndAllowZero()
    {
        var createValidator = new CreateRoleCommandValidator();
        var updateValidator = new UpdateRoleCommandValidator();

        createValidator
            .Validate(new CreateRoleCommand("A", "أ", "CODE", null, null, null, -1))
            .IsValid.Should()
            .BeFalse();
        createValidator
            .Validate(new CreateRoleCommand("A", "أ", "CODE", null, null, null, 0))
            .IsValid.Should()
            .BeTrue();

        updateValidator
            .Validate(new UpdateRoleCommand("id", "A", "أ", null, null, -1))
            .IsValid.Should()
            .BeFalse();
        updateValidator
            .Validate(new UpdateRoleCommand("id", "A", "أ", null, null, 0))
            .IsValid.Should()
            .BeTrue();
    }

    [Fact]
    public async Task CreateRole_FailsClosed_WhenCallerHasOnlyZeroOrExpiredOrInactiveRoles()
    {
        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IUserRepository>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var quota = Substitute.For<ITenantQuotaService>();
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.create", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var expiredAndInactive = AdminWithRoles(
            new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = CallerId,
                IsActive = false,
                Role = new RoleEntity
                {
                    Id = Guid.NewGuid(),
                    Priority = 1,
                    IsActive = true,
                },
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = CallerId,
                IsActive = true,
                ExpiresAt = DateTime.UtcNow.AddMinutes(-5),
                Role = new RoleEntity
                {
                    Id = Guid.NewGuid(),
                    Priority = 1,
                    IsActive = true,
                },
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = CallerId,
                IsActive = true,
                Role = new RoleEntity
                {
                    Id = Guid.NewGuid(),
                    Priority = 1,
                    IsActive = false,
                },
            }
        );
        adminRepo
            .GetWithRolesAsync(CallerId, Arg.Any<CancellationToken>())
            .Returns(expiredAndInactive);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(CallerId);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.HasPermissionForTenant("roles.create", TenantA).Returns(true);

        var handler = new CreateRoleCommandHandler(
            roleRepo,
            adminRepo,
            tenantRepo,
            CreateEncryption(),
            uow,
            quota,
            dataScope,
            currentUser,
            CreateLocalizer()
        );

        var res = await handler.Handle(
            new CreateRoleCommand("R", "ر", "R_CODE", null, null, TenantA.ToString(), 10),
            CancellationToken.None
        );

        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);
        await roleRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<RoleEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateRole_ForeignTenantWithPriorityZero_StillReturnsNotFound_WithoutAuthorityLeak()
    {
        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IUserRepository>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var quota = Substitute.For<ITenantQuotaService>();
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.create", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(CallerId);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.HasPermissionForTenant("roles.create", TenantB).Returns(false);

        var handler = new CreateRoleCommandHandler(
            roleRepo,
            adminRepo,
            tenantRepo,
            CreateEncryption(),
            uow,
            quota,
            dataScope,
            currentUser,
            CreateLocalizer()
        );

        var res = await handler.Handle(
            new CreateRoleCommand("R", "ر", "R_CODE", null, null, TenantB.ToString(), 0),
            CancellationToken.None
        );

        res.IsFailure.Should().BeTrue();
        res.Error.Type.Should().Be(ErrorType.NotFound);
        await adminRepo
            .DidNotReceive()
            .GetWithRolesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateRole_SystemProtectedAdmin_CanCreatePriorityZeroRole()
    {
        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IUserRepository>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<string>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<string>>>>()(CancellationToken.None)
            );
        var quota = Substitute.For<ITenantQuotaService>();
        quota.CanCreateRoleAsync(TenantA, Arg.Any<CancellationToken>()).Returns(Result.Success());
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.create", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        tenantRepo
            .GetByIdAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns(
                new TenantEntity
                {
                    Id = TenantA,
                    Code = "T1",
                    Name = "T1",
                }
            );
        RoleEntity? saved = null;
        await roleRepo.AddAsync(Arg.Do<RoleEntity>(r => saved = r), Arg.Any<CancellationToken>());

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(CallerId);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.HasPermissionForTenant("roles.create", TenantA).Returns(true);

        var handler = new CreateRoleCommandHandler(
            roleRepo,
            adminRepo,
            tenantRepo,
            CreateEncryption(),
            uow,
            quota,
            dataScope,
            currentUser,
            CreateLocalizer()
        );

        var res = await handler.Handle(
            new CreateRoleCommand("Super", "سوبر", "SUPER_COPY", null, null, TenantA.ToString(), 0),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        saved.Should().NotBeNull();
        saved!.Priority.Should().Be(0);
    }

    [Fact]
    public async Task CloneRole_WhenSourcePriorityIsIntMaxValue_ClampsInsteadOfOverflowingToNegative()
    {
        var sourceRoleId = Guid.NewGuid();
        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IUserRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<Guid>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<Guid>>>>()(CancellationToken.None)
            );

        roleRepo
            .GetWithPermissionsAsync(sourceRoleId, Arg.Any<CancellationToken>())
            .Returns(
                new RoleEntity
                {
                    Id = sourceRoleId,
                    TenantId = TenantA,
                    Code = "LOWEST",
                    NameEn = "Lowest",
                    NameAr = "أدنى",
                    Priority = int.MaxValue,
                    RolePermissions = [],
                }
            );
        adminRepo
            .GetWithRolesAsync(CallerId, Arg.Any<CancellationToken>())
            .Returns(
                AdminWithRoles(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        UserId = CallerId,
                        IsActive = true,
                        Role = new RoleEntity
                        {
                            Id = Guid.NewGuid(),
                            Priority = 5,
                            IsActive = true,
                        },
                    }
                )
            );
        RoleEntity? cloned = null;
        await roleRepo.AddAsync(Arg.Do<RoleEntity>(r => cloned = r), Arg.Any<CancellationToken>());

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(CallerId);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.HasPermissionForTenant("roles.create", TenantA).Returns(true);
        currentUser.Permissions.Returns([]);

        var handler = new CloneRoleCommandHandler(
            roleRepo,
            currentUser,
            CreateLocalizer(),
            adminRepo,
            unitOfWork: uow
        );

        var res = await handler.Handle(
            new CloneRoleCommand(sourceRoleId, "Clone", "نسخة", null, null),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        cloned.Should().NotBeNull();
        cloned!.Priority.Should().Be(int.MaxValue);
    }

    [Fact]
    public async Task RemoveMember_AllowsSelfRemoval_WhenOnlySoftDeletedRestrictionExists()
    {
        var groupId = Guid.NewGuid();
        var repo = Substitute.For<IUserGroupRepository>();
        var adminRepo = Substitute.For<IUserRepository>();
        var group = new UserGroupEntity
        {
            Id = groupId,
            TenantId = TenantA,
            Code = "DEL_RES",
            NameEn = "G",
            NameAr = "م",
            UserGroupRestrictions =
            [
                new UserGroupRestriction
                {
                    Id = Guid.NewGuid(),
                    UserGroupId = groupId,
                    PermissionCode = "crm.leads",
                    RestrictedFieldsJson = "[\"email\"]",
                    IsDeleted = true,
                },
            ],
        };
        repo.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);
        repo.GetByIdWithDetailsAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);
        repo.RemoveMemberAsync(groupId, CallerId, Arg.Any<CancellationToken>()).Returns(true);
        adminRepo
            .GetExistingIdsIgnoreFiltersAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                TenantA,
                Arg.Any<CancellationToken>()
            )
            .Returns([CallerId]);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(CallerId);
        currentUser.HasPermissionForTenant("user_groups.update", TenantA).Returns(true);

        var handler = new RemoveMemberFromGroupCommandHandler(
            repo,
            adminRepo,
            currentUser,
            CreateEncryption(groupId),
            CreateLocalizer()
        );
        // Also map CallerId string decryption
        var enc = CreateEncryption(groupId);
        enc.TryDecrypt(CallerId.ToString()).Returns(CallerId);
        handler = new RemoveMemberFromGroupCommandHandler(
            repo,
            adminRepo,
            currentUser,
            enc,
            CreateLocalizer()
        );

        var res = await handler.Handle(
            new RemoveMemberFromGroupCommand(groupId.ToString(), CallerId.ToString()),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        await repo.Received(1).RemoveMemberAsync(groupId, CallerId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UserGroupRepository_GetGroupsForAdminAsync_LoadsRestrictionsAndExcludesDeletedLinks()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var childGroupId = Guid.NewGuid();
        var deletedMembershipGroupId = Guid.NewGuid();
        var deletedGroupId = Guid.NewGuid();

        using (
            var seeder = IdentityTestDbContextFactory.Create(tenantId: null, databaseName: dbName)
        )
        {
            var activeChildGroup = new UserGroupEntity
            {
                Id = childGroupId,
                TenantId = TenantB,
                Code = "CHILD_RESTRICTED",
                NameEn = "Child Restricted",
                NameAr = "مقيد",
                IsActive = true,
                UserGroupMemberships =
                [
                    new UserGroupMembership
                    {
                        Id = Guid.NewGuid(),
                        UserId = CallerId,
                        UserGroupId = childGroupId,
                    },
                ],
                UserGroupRestrictions =
                [
                    new UserGroupRestriction
                    {
                        Id = Guid.NewGuid(),
                        UserGroupId = childGroupId,
                        PermissionCode = "crm.opportunities",
                        RestrictedFieldsJson = "[\"estimatedValue\"]",
                    },
                ],
            };
            var revokedMembershipGroup = new UserGroupEntity
            {
                Id = deletedMembershipGroupId,
                TenantId = TenantA,
                Code = "OLD_MEMBER",
                NameEn = "Old Member",
                NameAr = "قديم",
                IsActive = true,
                UserGroupMemberships =
                [
                    new UserGroupMembership
                    {
                        Id = Guid.NewGuid(),
                        UserId = CallerId,
                        UserGroupId = deletedMembershipGroupId,
                        IsDeleted = true,
                    },
                ],
            };
            var deletedGroup = new UserGroupEntity
            {
                Id = deletedGroupId,
                TenantId = TenantA,
                Code = "DELETED_GRP",
                NameEn = "Deleted",
                NameAr = "محذوف",
                IsDeleted = true,
                UserGroupMemberships =
                [
                    new UserGroupMembership
                    {
                        Id = Guid.NewGuid(),
                        UserId = CallerId,
                        UserGroupId = deletedGroupId,
                    },
                ],
            };

            seeder
                .Set<UserGroupEntity>()
                .AddRange(activeChildGroup, revokedMembershipGroup, deletedGroup);
            await seeder.SaveChangesAsync();
        }

        // Caller's ambient context is TenantA, yet GetGroupsForAdminAsync still discovers TenantB group.
        using var context = IdentityTestDbContextFactory.Create(
            tenantId: TenantA,
            databaseName: dbName
        );
        var repository = new UserGroupRepository(context);

        var groups = await repository.GetGroupsForAdminAsync(CallerId, CancellationToken.None);

        groups.Should().ContainSingle(g => g.Id == childGroupId);
        groups[0]
            .UserGroupRestrictions.Should()
            .ContainSingle(r => r.PermissionCode == "crm.opportunities");
    }

    [Fact]
    public async Task CloneRole_ShouldFailClosed_WhenCallerHasZeroActiveScopedRoles()
    {
        var sourceRoleId = Guid.NewGuid();
        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IUserRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<Guid>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<Guid>>>>()(CancellationToken.None)
            );

        roleRepo
            .GetWithPermissionsAsync(sourceRoleId, Arg.Any<CancellationToken>())
            .Returns(
                new RoleEntity
                {
                    Id = sourceRoleId,
                    TenantId = TenantA,
                    Code = "BASIC_VIEWER",
                    NameEn = "Basic Viewer",
                    NameAr = "مشاهد",
                    Priority = 50,
                    RolePermissions = [],
                }
            );
        adminRepo
            .GetWithRolesAsync(CallerId, Arg.Any<CancellationToken>())
            .Returns(AdminWithRoles());

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(CallerId);
        currentUser.TenantId.Returns(TenantA);
        currentUser.EffectiveTenantId.Returns(TenantA);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.HasPermissionForTenant("roles.create", TenantA).Returns(true);
        currentUser.Permissions.Returns([]);

        var handler = new CloneRoleCommandHandler(
            roleRepo,
            currentUser,
            CreateLocalizer(),
            adminRepo,
            unitOfWork: uow
        );

        var res = await handler.Handle(
            new CloneRoleCommand(sourceRoleId, "Clone", "نسخة", null, null),
            CancellationToken.None
        );

        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);
        await roleRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<RoleEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CloneRole_ShouldExcludeSoftDeletedPermissions_FromClonedRole()
    {
        var sourceRoleId = Guid.NewGuid();
        var activePerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "roles",
            Action = "view",
            IsDeleted = false,
        };
        var deletedPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "roles",
            Action = "delete",
            IsDeleted = true,
        };

        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IUserRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<Guid>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<Guid>>>>()(CancellationToken.None)
            );

        roleRepo
            .GetWithPermissionsAsync(sourceRoleId, Arg.Any<CancellationToken>())
            .Returns(
                new RoleEntity
                {
                    Id = sourceRoleId,
                    TenantId = TenantA,
                    Code = "MIXED",
                    NameEn = "Mixed",
                    NameAr = "مختلط",
                    Priority = 20,
                    RolePermissions =
                    [
                        new RolePermission
                        {
                            RoleId = sourceRoleId,
                            PermissionId = activePerm.Id,
                            Permission = activePerm,
                            IsDeleted = false,
                        },
                        new RolePermission
                        {
                            RoleId = sourceRoleId,
                            PermissionId = deletedPerm.Id,
                            Permission = deletedPerm,
                            IsDeleted = false,
                        },
                    ],
                }
            );
        adminRepo
            .GetWithRolesAsync(CallerId, Arg.Any<CancellationToken>())
            .Returns(
                AdminWithRoles(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        UserId = CallerId,
                        TenantId = TenantA,
                        IsActive = true,
                        Role = new RoleEntity
                        {
                            Id = Guid.NewGuid(),
                            Priority = 5,
                            IsActive = true,
                        },
                    }
                )
            );
        List<RolePermission>? addedPermissions = null;
        await roleRepo.AddPermissionsDirectAsync(
            Arg.Do<IEnumerable<RolePermission>>(rps => addedPermissions = rps.ToList()),
            Arg.Any<CancellationToken>()
        );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(CallerId);
        currentUser.TenantId.Returns(TenantA);
        currentUser.EffectiveTenantId.Returns(TenantA);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.HasPermissionForTenant("roles.create", TenantA).Returns(true);
        currentUser.Permissions.Returns(["roles.view", "roles.delete"]);

        var handler = new CloneRoleCommandHandler(
            roleRepo,
            currentUser,
            CreateLocalizer(),
            adminRepo,
            unitOfWork: uow
        );

        var res = await handler.Handle(
            new CloneRoleCommand(sourceRoleId, "Clean Clone", "نسخة نظيفة", null, null),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        addedPermissions.Should().NotBeNull();
        addedPermissions!.Should().ContainSingle(rp => rp.PermissionId == activePerm.Id);
    }

    [Fact]
    public void RolePriorityPolicyHelper_NonMembershipCaller_IgnoresForeignNonInheritingTenantRole()
    {
        var admin = AdminWithRoles(
            new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = CallerId,
                TenantId = TenantA,
                InheritToChildren = false,
                IsActive = true,
                Role = new RoleEntity
                {
                    Id = Guid.NewGuid(),
                    Priority = 1,
                    IsActive = true,
                },
            },
            new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = CallerId,
                TenantId = TenantB,
                InheritToChildren = false,
                IsActive = true,
                Role = new RoleEntity
                {
                    Id = Guid.NewGuid(),
                    Priority = 50,
                    IsActive = true,
                },
            }
        );

        var priority =
            Identity.Application.Services.RolePriorityPolicyHelper.GetCallerMinActiveRolePriority(
                admin,
                DateTime.UtcNow,
                activeTenantId: TenantB,
                isSystemProtectedAdmin: false
            );

        priority.Should().Be(50);
    }

    [Fact]
    public async Task BulkDeleteUserGroups_CascadeAdmins_FailsClosed_WhenCallerAdminRecordMissing()
    {
        var groupId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var repository = Substitute.For<IUserGroupRepository>();
        var idEncryption = CreateEncryption(groupId);
        idEncryption.Decrypt(groupId.ToString()).Returns(groupId);
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(
                TenantA,
                "Identity.BulkOperations.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        repository
            .GetByIdWithDetailsAsync(groupId, Arg.Any<CancellationToken>())
            .Returns(
                new UserGroupEntity
                {
                    Id = groupId,
                    TenantId = TenantA,
                    UserGroupMemberships =
                    [
                        new UserGroupMembership
                        {
                            Id = Guid.NewGuid(),
                            UserId = memberId,
                            UserGroupId = groupId,
                        },
                    ],
                }
            );

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetWithRolesAsync(CallerId, Arg.Any<CancellationToken>())
            .Returns((AdminEntity?)null);

        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(CallerId);
        user.TenantId.Returns(TenantA);
        user.EffectiveTenantId.Returns(TenantA);
        user.IsSystemProtectedAdmin.Returns(false);
        user.HasPermissionForTenant("user_groups.delete", TenantA).Returns(true);
        user.HasPermissionForTenant("users.delete", TenantA).Returns(true);

        var handler = new BulkDeleteUserGroupsCommandHandler(
            repository,
            idEncryption,
            featureChecker,
            user,
            CreateLocalizer(),
            adminRepo,
            dataScopeService: dataScope
        );

        var result = await handler.Handle(
            new BulkDeleteUserGroupsCommand([groupId.ToString()], CascadeAdmins: true),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await repository
            .DidNotReceive()
            .BulkDeleteAsync(
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }
}
