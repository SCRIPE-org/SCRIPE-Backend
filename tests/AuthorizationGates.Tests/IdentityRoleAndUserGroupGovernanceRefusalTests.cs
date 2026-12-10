using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Account;
using Identity.Application.Commands.Role;
using Identity.Application.Commands.UserGroup;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Role;
using Identity.Application.DTOs.UserGroup;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;
using AdminEntity = Identity.Domain.Entities.Admin;
using RoleEntity = Identity.Domain.Entities.Role;
using TenantEntity = Identity.Domain.Entities.Tenant;
using UserGroupEntity = Identity.Domain.Entities.UserGroup;

namespace AuthorizationGates.Tests;

/// <summary>
/// Authorization refusal coverage and positive controls for role priority governance,
/// user-group restriction self-evasion prevention, and PAT exclusion on governance escalation.
/// </summary>
public sealed class IdentityRoleAndUserGroupGovernanceRefusalTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid CallerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid GroupId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid RoleId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private readonly PassthroughLocalizer _l = new();
    private readonly FakeIdEncryptionService _enc = new();

    private static AdminEntity AdminWithPriority(
        Guid adminId,
        int priority,
        bool isActiveRole = true
    )
    {
        var role = new RoleEntity
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            Code = "CALLER_ROLE",
            NameEn = "Caller",
            NameAr = "Caller",
            Priority = priority,
            IsActive = isActiveRole,
            IsDeleted = false,
        };
        var admin = new AdminEntity
        {
            Id = adminId,
            TenantId = TenantA,
            Username = "caller",
            Email = "caller@example.test",
        };
        admin.AdminRoles.Add(
            new AdminRole
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                RoleId = role.Id,
                Role = role,
                IsActive = true,
                IsDeleted = false,
            }
        );
        return admin;
    }

    private static UserGroupEntity RestrictingGroupFor(
        Guid groupId,
        Guid memberId,
        bool deletedRestriction = false
    ) =>
        new()
        {
            Id = groupId,
            TenantId = TenantA,
            Code = "RESTRICTED_GRP",
            NameEn = "Restricted",
            NameAr = "مقيد",
            IsActive = true,
            AdminUserGroups =
            [
                new AdminUserGroup
                {
                    Id = Guid.NewGuid(),
                    AdminId = memberId,
                    UserGroupId = groupId,
                },
            ],
            UserGroupRestrictions =
            [
                new UserGroupRestriction
                {
                    Id = Guid.NewGuid(),
                    UserGroupId = groupId,
                    PermissionCode = "crm.opportunities",
                    RestrictedFieldsJson = "[\"estimatedValue\"]",
                    IsDeleted = deletedRestriction,
                },
            ],
        };

    // ── CreateRole / UpdateRole / CloneRole ────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(CreateRoleCommandHandler),
        "non-protected caller cannot create a role with reserved priority <= 0 or with zero active roles"
    )]
    public async Task CreateRole_ShouldRefuse_WhenNonProtectedCallerClaimsPriorityZero()
    {
        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var quota = Substitute.For<ITenantQuotaService>();
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.create", Arg.Any<CancellationToken>())
            .Returns([TenantA]);
        adminRepo
            .GetWithRolesAsync(CallerId, Arg.Any<CancellationToken>())
            .Returns(AdminWithPriority(CallerId, 5));

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("roles.create");

        var handler = new CreateRoleCommandHandler(
            roleRepo,
            adminRepo,
            tenantRepo,
            _enc,
            uow,
            quota,
            dataScope,
            caller,
            _l
        );

        var result = await handler.Handle(
            new CreateRoleCommand("Zero", "صفر", "ZERO_ROLE", null, null, TenantA.ToString(), 0),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);
        await roleRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<RoleEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateRoleCommandHandler),
        "non-protected caller cannot assign priority <= 0 or mutate role using inactive role authority"
    )]
    public async Task UpdateRole_ShouldRefuse_WhenNonProtectedCallerHasOnlyInactiveRole()
    {
        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.update", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        roleRepo
            .GetByIdAsync(RoleId, Arg.Any<CancellationToken>())
            .Returns(
                new RoleEntity
                {
                    Id = RoleId,
                    TenantId = TenantA,
                    Code = "TARGET",
                    NameEn = "Target",
                    NameAr = "هدف",
                    Priority = 10,
                }
            );
        adminRepo
            .GetWithRolesAsync(CallerId, Arg.Any<CancellationToken>())
            .Returns(AdminWithPriority(CallerId, 1, isActiveRole: false));

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("roles.update");

        var handler = new UpdateRoleCommandHandler(
            roleRepo,
            adminRepo,
            _enc,
            uow,
            dataScope,
            caller,
            _l
        );

        var result = await handler.Handle(
            new UpdateRoleCommand(RoleId.ToString(), "Target", "هدف", null, null, 20),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(CloneRoleCommandHandler),
        "non-protected caller cannot clone a role whose priority is higher than caller's active role priority"
    )]
    public async Task CloneRole_ShouldRefuse_WhenSourceRoleHasHigherPrivilegeThanCaller()
    {
        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.create", Arg.Any<CancellationToken>())
            .Returns([TenantA]);
        roleRepo
            .GetWithPermissionsAsync(RoleId, Arg.Any<CancellationToken>())
            .Returns(
                new RoleEntity
                {
                    Id = RoleId,
                    TenantId = TenantA,
                    Code = "HIGH",
                    NameEn = "High",
                    NameAr = "عالي",
                    Priority = 2,
                }
            );
        adminRepo
            .GetWithRolesAsync(CallerId, Arg.Any<CancellationToken>())
            .Returns(AdminWithPriority(CallerId, 10));

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("roles.create");

        var handler = new CloneRoleCommandHandler(
            roleRepo,
            caller,
            _l,
            adminRepo,
            dataScopeService: dataScope
        );

        var result = await handler.Handle(
            new CloneRoleCommand(RoleId, "Clone", "نسخة", null, null),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);
        await roleRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<RoleEntity>(), Arg.Any<CancellationToken>());
    }

    // ── UserGroup restriction self-evasion ────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(AddMembersToGroupCommandHandler),
        "non-protected caller cannot add themselves to a user group"
    )]
    public async Task AddMembersToGroup_ShouldRefuse_WhenCallerAddsSelf()
    {
        var repo = Substitute.For<IUserGroupRepository>();
        var group = RestrictingGroupFor(GroupId, CallerId);
        repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("user_groups.update");

        var handler = new AddMembersToGroupCommandHandler(
            repo,
            Substitute.For<IAdminRepository>(),
            caller,
            _enc,
            _l
        );

        var result = await handler.Handle(
            new AddMembersToGroupCommand(GroupId.ToString(), [CallerId.ToString()]),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await repo.DidNotReceive()
            .AddMembersAsync(
                Arg.Any<Guid>(),
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(SetGroupRestrictionsCommandHandler),
        "non-protected group member cannot alter restrictions on their own user group"
    )]
    public async Task SetGroupRestrictions_ShouldRefuse_WhenCallerIsActiveMember()
    {
        var repo = Substitute.For<IUserGroupRepository>();
        var group = RestrictingGroupFor(GroupId, CallerId);
        repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        repo.GetByIdWithDetailsAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("user_groups.update");

        var handler = new SetGroupRestrictionsCommandHandler(
            repo,
            _enc,
            caller,
            _l,
            Substitute.For<ICustomFieldRequiredFieldsQuery>()
        );

        var result = await handler.Handle(
            new SetGroupRestrictionsCommand(GroupId.ToString(), []),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await repo.DidNotReceiveWithAnyArgs().SetRestrictionsAsync(default, default!, default);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(RemoveMemberFromGroupCommandHandler),
        "non-protected member cannot remove self from a group carrying active field restrictions"
    )]
    public async Task RemoveMember_ShouldRefuse_WhenCallerRemovesSelfFromRestrictingGroup()
    {
        var repo = Substitute.For<IUserGroupRepository>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var group = RestrictingGroupFor(GroupId, CallerId);
        repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        repo.GetByIdWithDetailsAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        adminRepo
            .GetExistingIdsIgnoreFiltersAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                TenantA,
                Arg.Any<CancellationToken>()
            )
            .Returns([CallerId]);

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("user_groups.update");

        var handler = new RemoveMemberFromGroupCommandHandler(repo, adminRepo, caller, _enc, _l);

        var result = await handler.Handle(
            new RemoveMemberFromGroupCommand(GroupId.ToString(), CallerId.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await repo.DidNotReceive()
            .RemoveMemberAsync(GroupId, CallerId, Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateUserGroupCommandHandler),
        "non-protected member cannot deactivate their own restricting user group"
    )]
    public async Task UpdateUserGroup_ShouldRefuse_WhenMemberDeactivatesOwnRestrictingGroup()
    {
        var repo = Substitute.For<IUserGroupRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var group = RestrictingGroupFor(GroupId, CallerId);
        repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        repo.GetByIdWithDetailsAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("user_groups.update");

        var handler = new UpdateUserGroupCommandHandler(
            repo,
            Substitute.For<IRoleRepository>(),
            Substitute.For<IAdminRepository>(),
            uow,
            caller,
            _enc,
            _l
        );

        var result = await handler.Handle(
            new UpdateUserGroupCommand(
                GroupId.ToString(),
                "G",
                "G",
                null,
                null,
                [],
                IsActive: false
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteUserGroupCommandHandler),
        "non-protected member cannot delete their own restricting user group"
    )]
    public async Task DeleteUserGroup_ShouldRefuse_WhenMemberDeletesOwnRestrictingGroup()
    {
        var repo = Substitute.For<IUserGroupRepository>();
        var group = RestrictingGroupFor(GroupId, CallerId);
        repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        repo.GetByIdWithDetailsAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("user_groups.delete");

        var handler = new DeleteUserGroupCommandHandler(
            repo,
            Substitute.For<IIdentityUnitOfWork>(),
            caller,
            _enc,
            Substitute.For<ITenantQuotaService>(),
            _l,
            Substitute.For<IAdminRepository>()
        );

        var result = await handler.Handle(
            new DeleteUserGroupCommand(GroupId.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await repo.DidNotReceive()
            .BulkDeleteAsync(
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(BulkDeleteUserGroupsCommandHandler),
        "non-protected member cannot bulk-delete a batch containing their own restricting group"
    )]
    public async Task BulkDeleteUserGroups_ShouldRefuse_WhenBatchContainsOwnRestrictingGroup()
    {
        var repo = Substitute.For<IUserGroupRepository>();
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(
                TenantA,
                "Identity.BulkOperations.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        repo.GetByIdWithDetailsAsync(GroupId, Arg.Any<CancellationToken>())
            .Returns(RestrictingGroupFor(GroupId, CallerId));

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("user_groups.delete");

        var handler = new BulkDeleteUserGroupsCommandHandler(repo, _enc, features, caller, _l);

        var result = await handler.Handle(
            new BulkDeleteUserGroupsCommand([GroupId.ToString()]),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await repo.DidNotReceive()
            .BulkDeleteAsync(
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(BulkUpdateUserGroupsStatusCommandHandler),
        "non-protected member cannot bulk-deactivate a batch containing their own restricting group"
    )]
    public async Task BulkUpdateUserGroupsStatus_ShouldRefuse_WhenDeactivatingOwnRestrictingGroup()
    {
        var repo = Substitute.For<IUserGroupRepository>();
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(
                TenantA,
                "Identity.BulkOperations.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        repo.GetByIdWithDetailsAsync(GroupId, Arg.Any<CancellationToken>())
            .Returns(RestrictingGroupFor(GroupId, CallerId));

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("user_groups.update");

        var handler = new BulkUpdateUserGroupsStatusCommandHandler(
            repo,
            _enc,
            features,
            caller,
            _l
        );

        var result = await handler.Handle(
            new BulkUpdateUserGroupsStatusCommand([GroupId.ToString()], IsActive: false),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await repo.DidNotReceive()
            .BulkUpdateStatusAsync(
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(BulkDeleteAllUserGroupsCommandHandler),
        "non-protected member cannot bulk-delete-all when filter matches their own restricting group"
    )]
    public async Task BulkDeleteAllUserGroups_ShouldRefuse_WhenMatchingOwnRestrictingGroup()
    {
        var repo = Substitute.For<IUserGroupRepository>();
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(
                TenantA,
                "Identity.BulkOperations.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var group = RestrictingGroupFor(GroupId, CallerId);
        repo.GetPagedAsync(
                1,
                100,
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(([group], 1));
        repo.GetGroupsForAdminAsync(CallerId, Arg.Any<CancellationToken>()).Returns([group]);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("user_groups.delete", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("user_groups.delete");

        var handler = new BulkDeleteAllUserGroupsCommandHandler(
            repo,
            features,
            caller,
            _l,
            dataScope
        );

        var result = await handler.Handle(
            new BulkDeleteAllUserGroupsCommand(new BulkUserGroupsFilterRequest()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await repo.DidNotReceive()
            .BulkDeleteAsync(
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(BulkUpdateAllUserGroupsStatusCommandHandler),
        "non-protected member cannot bulk-deactivate-all when filter matches their own restricting group"
    )]
    public async Task BulkUpdateAllUserGroupsStatus_ShouldRefuse_WhenDeactivatingOwnRestrictingGroup()
    {
        var repo = Substitute.For<IUserGroupRepository>();
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(
                TenantA,
                "Identity.BulkOperations.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var group = RestrictingGroupFor(GroupId, CallerId);
        repo.GetPagedAsync(
                1,
                100,
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(([group], 1));
        repo.GetGroupsForAdminAsync(CallerId, Arg.Any<CancellationToken>()).Returns([group]);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("user_groups.update", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("user_groups.update");

        var handler = new BulkUpdateAllUserGroupsStatusCommandHandler(
            repo,
            features,
            caller,
            _l,
            dataScope
        );

        var result = await handler.Handle(
            new BulkUpdateAllUserGroupsStatusCommand(
                new BulkUserGroupsFilterRequest(),
                IsActive: false
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await repo.DidNotReceive()
            .BulkUpdateStatusAsync(
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    // ── PAT governance exclusion ───────────────────────────────────────────────

    [Fact]
    public async Task CreateAccountGovernanceAction_ShouldRefuse_WhenAuthenticatedViaPersonalAccessToken()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(CallerId);
        currentUser.IsPersonalAccessToken.Returns(true);
        var adminRepo = Substitute.For<IAdminRepository>();

        var handler = new CreateAccountGovernanceActionCommandHandler(
            currentUser,
            Substitute.For<ISovereignAccountRepository>(),
            Substitute.For<IIdentityUnitOfWork>(),
            _enc,
            Substitute.For<IAuditService>(),
            _l,
            adminRepo
        );

        var result = await handler.Handle(
            new CreateAccountGovernanceActionCommand(
                new CreateAccountGovernanceActionRequest(
                    "BreakGlass",
                    null,
                    ["roles.view"],
                    null,
                    null,
                    "test"
                )
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await adminRepo
            .DidNotReceive()
            .GetWithRolesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    // ── DeleteRole priority governance & MembershipMode isolation ──────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteRoleCommandHandler),
        "non-protected caller cannot delete a higher-privilege or peer role even when zero admins hold it"
    )]
    public async Task DeleteRole_ShouldRefuse_WhenCallerLacksPriorityOverZeroAdminTarget()
    {
        var targetRole = new RoleEntity
        {
            Id = RoleId,
            TenantId = TenantA,
            Code = "SENIOR_MANAGER",
            NameEn = "Senior Manager",
            NameAr = "مدير أول",
            Priority = 5,
            IsSystem = false,
            IsActive = true,
            IsDeleted = false,
        };
        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo.GetByIdAsync(RoleId, Arg.Any<CancellationToken>()).Returns(targetRole);
        roleRepo.CountAdminsWithRoleAsync(RoleId, Arg.Any<CancellationToken>()).Returns(0);

        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo
            .GetWithRolesAsync(CallerId, Arg.Any<CancellationToken>())
            .Returns(AdminWithPriority(CallerId, 50));

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.delete", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var guardian = Substitute.For<ITenantGuardianService>();
        guardian
            .ValidateRoleDeletion(RoleId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("roles.delete");

        var handler = new DeleteRoleCommandHandler(
            roleRepo,
            adminRepo,
            _enc,
            Substitute.For<IIdentityUnitOfWork>(),
            dataScope,
            guardian,
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<ITenantQuotaService>(),
            _l,
            caller
        );

        var result = await handler.Handle(
            new DeleteRoleCommand(RoleId.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);
        roleRepo.DidNotReceive().Delete(Arg.Any<RoleEntity>());
    }

    [Fact]
    public async Task DeleteRole_ShouldRefuse_WhenCallerLacksPriorityEvenWithFallbackRole()
    {
        var fallbackRoleId = Guid.NewGuid();
        var targetRole = new RoleEntity
        {
            Id = RoleId,
            TenantId = TenantA,
            Code = "SENIOR_ADMIN",
            NameEn = "Senior Admin",
            NameAr = "مشرف أول",
            Priority = 5,
            IsSystem = false,
            IsActive = true,
            IsDeleted = false,
        };
        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo.GetByIdAsync(RoleId, Arg.Any<CancellationToken>()).Returns(targetRole);
        roleRepo.CountAdminsWithRoleAsync(RoleId, Arg.Any<CancellationToken>()).Returns(3);
        roleRepo
            .GetByIdAsync(fallbackRoleId, Arg.Any<CancellationToken>())
            .Returns(
                new RoleEntity
                {
                    Id = fallbackRoleId,
                    TenantId = TenantA,
                    Code = "LOW_VIEWER",
                    Priority = 90,
                    IsActive = true,
                }
            );

        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo
            .GetWithRolesAsync(CallerId, Arg.Any<CancellationToken>())
            .Returns(AdminWithPriority(CallerId, 50));

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.delete", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var guardian = Substitute.For<ITenantGuardianService>();
        guardian
            .ValidateRoleDeletion(RoleId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("roles.delete");

        var handler = new DeleteRoleCommandHandler(
            roleRepo,
            adminRepo,
            _enc,
            Substitute.For<IIdentityUnitOfWork>(),
            dataScope,
            guardian,
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<ITenantQuotaService>(),
            _l,
            caller
        );

        var result = await handler.Handle(
            new DeleteRoleCommand(RoleId.ToString(), fallbackRoleId.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);
        await adminRepo
            .DidNotReceive()
            .TransferAdminsFromRoleToRoleAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
        roleRepo.DidNotReceive().Delete(Arg.Any<RoleEntity>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(CreateRoleCommandHandler),
        "standing membership-mode caller is isolated to target-tenant role priority and cannot leverage home-tenant roles or platform role codes"
    )]
    public async Task CreateRole_ShouldRefuse_WhenMembershipModeCallerReliesOnHomePriorityOrPlatformRoleCode()
    {
        var targetTenant = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo
            .GetByCodeForTenantOrSystemAsync(
                "TENANT_OPERATOR",
                targetTenant,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new RoleEntity
                {
                    Id = Guid.NewGuid(),
                    TenantId = targetTenant,
                    Code = "TENANT_OPERATOR",
                    Priority = 50,
                    IsActive = true,
                    IsDeleted = false,
                }
            );

        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo
            .GetWithRolesAsync(CallerId, Arg.Any<CancellationToken>())
            .Returns(AdminWithPriority(CallerId, 1));

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.create", Arg.Any<CancellationToken>())
            .Returns([targetTenant]);

        var caller = Substitute.For<ICurrentUser>();
        caller.Id.Returns(CallerId);
        caller.IsAuthenticated.Returns(true);
        caller.IsSystemProtectedAdmin.Returns(false);
        caller.IsMembershipContext.Returns(true);
        caller.TenantId.Returns(targetTenant);
        caller.EffectiveTenantId.Returns(targetTenant);
        caller.ClaimTenantId.Returns(TenantA);
        caller.Roles.Returns(["TENANT_OPERATOR", "SUPER_ADMIN"]);
        caller.HasPermissionForTenant("roles.create", targetTenant).Returns(true);

        var handler = new CreateRoleCommandHandler(
            roleRepo,
            adminRepo,
            Substitute.For<ITenantRepository>(),
            _enc,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<ITenantQuotaService>(),
            dataScope,
            caller,
            _l
        );

        var result = await handler.Handle(
            new CreateRoleCommand(
                "Escalated",
                "مصعد",
                "ESC_ROLE",
                null,
                null,
                targetTenant.ToString(),
                10
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);
        await adminRepo
            .DidNotReceive()
            .GetWithRolesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await roleRepo
            .DidNotReceive()
            .GetByCodeForTenantOrSystemAsync(
                "SUPER_ADMIN",
                targetTenant,
                Arg.Any<CancellationToken>()
            );
        await roleRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<RoleEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(BulkDeleteRolesCommandHandler),
        "caller lacking roles.delete permission in tenant is forbidden before bulk deleting roles"
    )]
    public async Task BulkDeleteRoles_ShouldRefuse_WhenCallerLacksRolesDeletePermission()
    {
        var roleRepo = Substitute.For<IRoleRepository>();
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(
                TenantA,
                "Identity.BulkOperations.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var caller = FakeCurrentUser.Authenticated().WithId(CallerId).ForTenant(TenantA);
        var handler = new BulkDeleteRolesCommandHandler(roleRepo, features, caller, _l);

        var result = await handler.Handle(
            new BulkDeleteRolesCommand([RoleId]),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await roleRepo
            .DidNotReceive()
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(BulkDeleteAllRolesCommandHandler),
        "caller lacking roles.delete permission for target tenant is refused with NotFound before bulk deleting all roles"
    )]
    public async Task BulkDeleteAllRoles_ShouldRefuse_WhenCallerLacksRolesDeletePermissionForTenant()
    {
        var roleRepo = Substitute.For<IRoleRepository>();
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(
                TenantA,
                "Identity.BulkOperations.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var dataScope = Substitute.For<IDataScopeService>();

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("tenant-a-token").Returns(TenantA);
        var caller = FakeCurrentUser.Authenticated().WithId(CallerId).ForTenant(TenantA);
        var handler = new BulkDeleteAllRolesCommandHandler(
            roleRepo,
            caller,
            features,
            _l,
            dataScope,
            idEncryption: idEncryption
        );

        var result = await handler.Handle(
            new BulkDeleteAllRolesCommand(new BulkRolesFilterRequest(TenantId: "tenant-a-token")),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(CreateRoleFromTemplateCommandHandler),
        "refuses role template provisioning when required module feature is disabled or caller lacks template permissions"
    )]
    public async Task CreateRoleFromTemplate_ShouldRefuse_WhenFeatureDisabledOrCallerLacksTemplatePermissions()
    {
        var permRepo = Substitute.For<IPermissionRepository>();
        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(TenantA, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("tenant-a-token").Returns(TenantA);
        var caller = FakeCurrentUser.Authenticated().WithId(CallerId).ForTenant(TenantA);
        var handler = new CreateRoleFromTemplateCommandHandler(
            Substitute.For<AstraFlow.Mediator.ISender>(),
            permRepo,
            tenantPermRepo,
            idEncryption,
            caller,
            features
        );

        var result = await handler.Handle(
            new CreateRoleFromTemplateCommand(
                Identity.Application.Services.RoleTemplateCatalog.All[0].Key,
                TenantId: "tenant-a-token"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }
}
