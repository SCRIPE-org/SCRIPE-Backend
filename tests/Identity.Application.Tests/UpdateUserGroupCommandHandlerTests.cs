using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.UserGroup;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// Same gap as the Create handlers: RoleIds passed straight to SetRolesAsync with zero
/// validation. Also verifies the all-or-nothing behavior this fix introduced: if role
/// validation fails, the group's scalar-field edits must not be persisted either.
/// </summary>
public sealed class UpdateUserGroupCommandHandlerTests
{
    private readonly IUserGroupRepository _repo = Substitute.For<IUserGroupRepository>();
    private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
    private readonly IUserRepository _adminRepository = Substitute.For<IUserRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdateUserGroupCommandHandler _handler;

    private static readonly Guid GroupId = Guid.NewGuid();
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid RoleId = Guid.NewGuid();

    public UpdateUserGroupCommandHandlerTests()
    {
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        _l.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());

        _idEncryption.TryDecrypt("group-id").Returns(GroupId);
        _idEncryption.TryDecrypt("role-id").Returns(RoleId);
        // Default: caller bypasses the new RoleAssignabilityGuard priority/permission-escalation
        // check so pre-existing tests below (which predate that check) keep testing only what
        // they were written to test. Tests that target the new escalation checks override this.
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.HasPermissionForTenant(Arg.Any<string>(), Arg.Any<Guid?>()).Returns(true);
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.ArgAt<Func<CancellationToken, Task>>(0)(ci.ArgAt<CancellationToken>(1))
            );

        _handler = new UpdateUserGroupCommandHandler(
            _repo,
            _roleRepository,
            _adminRepository,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            _l
        );
    }

    private static UpdateUserGroupCommand BuildCommand() =>
        new("group-id", "Updated EN", "Updated AR", null, null, ["role-id"], true);

    [Fact]
    public async Task Handle_SameTenantRole_UpdatesGroupAndRoles()
    {
        var group = new UserGroup
        {
            Id = GroupId,
            TenantId = TenantId,
            NameEn = "Old",
            NameAr = "Old",
        };
        _repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<Role>
                {
                    new()
                    {
                        Id = RoleId,
                        Code = "TENANT_ROLE",
                        TenantId = TenantId,
                    },
                }
            );

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        group.NameEn.Should().Be("Updated EN");
        await _repo
            .Received(1)
            .SetRolesAsync(
                GroupId,
                Arg.Is<IEnumerable<Guid>>(ids => ids.Contains(RoleId)),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_NonProtectedCallerCannotUpdateSystemGroup()
    {
        var group = new UserGroup
        {
            Id = GroupId,
            TenantId = null,
            NameEn = "System",
            NameAr = "System",
        };
        _repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.HasPermissionForTenant("user_groups.update", (Guid?)null).Returns(false);

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        group.NameEn.Should().Be("System");
        _repo.DidNotReceive().Update(Arg.Any<UserGroup>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SystemSuperAdminRole_Rejected_NoScalarOrRoleChangesPersisted()
    {
        var group = new UserGroup
        {
            Id = GroupId,
            TenantId = TenantId,
            NameEn = "Old",
            NameAr = "Old",
        };
        _repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<Role>
                {
                    new()
                    {
                        Id = RoleId,
                        Code = "SYSTEM_SUPER_ADMIN",
                        TenantId = null,
                    },
                }
            );

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _repo
            .DidNotReceive()
            .SetRolesAsync(
                Arg.Any<Guid>(),
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ForeignTenantRole_Rejected()
    {
        var foreignTenantId = Guid.NewGuid();
        var group = new UserGroup
        {
            Id = GroupId,
            TenantId = TenantId,
            NameEn = "Old",
            NameAr = "Old",
        };
        _repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<Role>
                {
                    new()
                    {
                        Id = RoleId,
                        Code = "TENANT_ROLE",
                        TenantId = foreignTenantId,
                    },
                }
            );

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// FIX 1: RoleAssignabilityGuard now also enforces AssignRoleToAdminCommandHandler's
    /// priority-based escalation check. A caller whose own best active role priority is not
    /// strictly better than the role being linked to the group must be rejected.
    /// </summary>
    [Fact]
    public async Task Handle_CallerRolePriorityInsufficient_Rejected_NoChangesPersisted()
    {
        var callerAdminId = Guid.NewGuid();
        var callerRoleId = Guid.NewGuid();
        var group = new UserGroup
        {
            Id = GroupId,
            TenantId = TenantId,
            NameEn = "Old",
            NameAr = "Old",
        };
        _repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<Role>
                {
                    new()
                    {
                        Id = RoleId,
                        Code = "TENANT_ROLE",
                        TenantId = TenantId,
                        Priority = 10,
                    },
                }
            );

        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.Id.Returns(callerAdminId);
        _adminRepository
            .GetWithRolesAsync(callerAdminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = callerAdminId,
                    Username = "caller",
                    Email = "caller@example.test",
                    AdminRoles =
                    [
                        new UserRole
                        {
                            Id = Guid.NewGuid(),
                            AdminId = callerAdminId,
                            RoleId = callerRoleId,
                            Role = new Role
                            {
                                Id = callerRoleId,
                                Code = "CALLER_ROLE",
                                Priority = 10,
                            },
                            IsActive = true,
                        },
                    ],
                }
            );

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// FIX 1: permission-subset half of the escalation check -- a caller with sufficient
    /// priority headroom but who lacks a permission the target role grants must still be
    /// rejected.
    /// </summary>
    [Fact]
    public async Task Handle_CallerLacksPermissionGrantedByRole_Rejected_NoChangesPersisted()
    {
        var callerAdminId = Guid.NewGuid();
        var callerRoleId = Guid.NewGuid();
        var group = new UserGroup
        {
            Id = GroupId,
            TenantId = TenantId,
            NameEn = "Old",
            NameAr = "Old",
        };
        _repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<Role>
                {
                    new()
                    {
                        Id = RoleId,
                        Code = "TENANT_ROLE",
                        TenantId = TenantId,
                        Priority = 20,
                    },
                }
            );
        _roleRepository
            .GetWithPermissionsAsync(RoleId, Arg.Any<CancellationToken>())
            .Returns(
                new Role
                {
                    Id = RoleId,
                    Code = "TENANT_ROLE",
                    TenantId = TenantId,
                    Priority = 20,
                    RolePermissions =
                    [
                        new RolePermission
                        {
                            Permission = new Permission { Resource = "admins", Action = "create" },
                        },
                    ],
                }
            );

        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.Id.Returns(callerAdminId);
        _adminRepository
            .GetWithRolesAsync(callerAdminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = callerAdminId,
                    Username = "caller",
                    Email = "caller@example.test",
                    AdminRoles =
                    [
                        new UserRole
                        {
                            Id = Guid.NewGuid(),
                            AdminId = callerAdminId,
                            RoleId = callerRoleId,
                            Role = new Role
                            {
                                Id = callerRoleId,
                                Code = "CALLER_ROLE",
                                Priority = 5,
                                RolePermissions =
                                [
                                    new RolePermission
                                    {
                                        Permission = new Permission
                                        {
                                            Resource = "user_groups",
                                            Action = "view",
                                        },
                                    },
                                ],
                            },
                            IsActive = true,
                        },
                    ],
                }
            );

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// FIX 1: a caller who legitimately outranks the role AND already holds every permission it
    /// grants must succeed -- the new checks must not over-block.
    /// </summary>
    [Fact]
    public async Task Handle_CallerHasSufficientPriorityAndPermissions_UpdatesGroupAndRoles()
    {
        var callerAdminId = Guid.NewGuid();
        var callerRoleId = Guid.NewGuid();
        var group = new UserGroup
        {
            Id = GroupId,
            TenantId = TenantId,
            NameEn = "Old",
            NameAr = "Old",
        };
        _repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<Role>
                {
                    new()
                    {
                        Id = RoleId,
                        Code = "TENANT_ROLE",
                        TenantId = TenantId,
                        Priority = 20,
                    },
                }
            );
        _roleRepository
            .GetWithPermissionsAsync(RoleId, Arg.Any<CancellationToken>())
            .Returns(
                new Role
                {
                    Id = RoleId,
                    Code = "TENANT_ROLE",
                    TenantId = TenantId,
                    Priority = 20,
                    RolePermissions =
                    [
                        new RolePermission
                        {
                            Permission = new Permission { Resource = "admins", Action = "create" },
                        },
                    ],
                }
            );

        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.Id.Returns(callerAdminId);
        _adminRepository
            .GetWithRolesAsync(callerAdminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = callerAdminId,
                    Username = "caller",
                    Email = "caller@example.test",
                    AdminRoles =
                    [
                        new UserRole
                        {
                            Id = Guid.NewGuid(),
                            AdminId = callerAdminId,
                            RoleId = callerRoleId,
                            Role = new Role
                            {
                                Id = callerRoleId,
                                Code = "CALLER_ROLE",
                                Priority = 5,
                                RolePermissions =
                                [
                                    new RolePermission
                                    {
                                        Permission = new Permission
                                        {
                                            Resource = "admins",
                                            Action = "create",
                                        },
                                    },
                                ],
                            },
                            IsActive = true,
                        },
                    ],
                }
            );

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _repo
            .Received(1)
            .SetRolesAsync(
                GroupId,
                Arg.Is<IEnumerable<Guid>>(ids => ids.Contains(RoleId)),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// FIX 1: System Protected Admin bypasses both new checks entirely -- even though the caller
    /// here has NO roles/permissions of their own (which would otherwise fail both checks).
    /// </summary>
    [Fact]
    public async Task Handle_SystemProtectedAdminCaller_BypassesPriorityAndPermissionChecks_UpdatesGroupAndRoles()
    {
        var callerAdminId = Guid.NewGuid();
        var group = new UserGroup
        {
            Id = GroupId,
            TenantId = TenantId,
            NameEn = "Old",
            NameAr = "Old",
        };
        _repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        // A very high-privilege role -- would fail the priority check below if not bypassed.
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<Role>
                {
                    new()
                    {
                        Id = RoleId,
                        Code = "TENANT_ROLE",
                        TenantId = TenantId,
                        Priority = 0,
                    },
                }
            );

        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.Id.Returns(callerAdminId);
        // Caller has NO roles/permissions of their own -- would fail if not bypassed.
        _adminRepository
            .GetWithRolesAsync(callerAdminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = callerAdminId,
                    Username = "caller",
                    Email = "caller@example.test",
                }
            );

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _repo
            .Received(1)
            .SetRolesAsync(
                GroupId,
                Arg.Is<IEnumerable<Guid>>(ids => ids.Contains(RoleId)),
                Arg.Any<CancellationToken>()
            );
        await _roleRepository
            .DidNotReceive()
            .GetWithPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DeactivatingOwnRestrictingGroup_ForbidsNonProtectedMember_WhileReactivatingSucceeds()
    {
        var memberId = Guid.NewGuid();
        var group = new UserGroup
        {
            Id = GroupId,
            TenantId = TenantId,
            NameEn = "Old",
            NameAr = "Old",
            IsActive = true,
            AdminUserGroups =
            [
                new UserGroupMembership
                {
                    Id = Guid.NewGuid(),
                    AdminId = memberId,
                    UserGroupId = GroupId,
                },
            ],
            UserGroupRestrictions =
            [
                new UserGroupRestriction
                {
                    Id = Guid.NewGuid(),
                    UserGroupId = GroupId,
                    PermissionCode = "crm.opportunities",
                    RestrictedFieldsJson = "[\"estimatedValue\"]",
                },
            ],
        };
        _repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        _repo.GetByIdWithDetailsAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role>());

        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.Id.Returns(memberId);

        var deactivateResult = await _handler.Handle(
            new UpdateUserGroupCommand(
                "group-id",
                "Updated EN",
                "Updated AR",
                null,
                null,
                [],
                IsActive: false
            ),
            CancellationToken.None
        );

        deactivateResult.IsFailure.Should().BeTrue();
        deactivateResult.Error.Type.Should().Be(ErrorType.Forbidden);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        var reactivateResult = await _handler.Handle(
            new UpdateUserGroupCommand(
                "group-id",
                "Updated EN",
                "Updated AR",
                null,
                null,
                [],
                IsActive: true
            ),
            CancellationToken.None
        );

        reactivateResult.IsSuccess.Should().BeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UnauthorizedTenantCaller_ReturnsNotFoundBeforeRowVersionConcurrencyCheck()
    {
        var foreignTenantId = Guid.NewGuid();
        var group = new UserGroup
        {
            Id = GroupId,
            TenantId = foreignTenantId,
            NameEn = "Old",
            NameAr = "Old",
        };
        typeof(UserGroup)
            .GetProperty(nameof(UserGroup.RowVersion))
            ?.SetValue(group, new byte[] { 1, 2, 3, 4 });
        _repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.HasPermissionForTenant("user_groups.update", foreignTenantId).Returns(false);

        var cmd = BuildCommand();
        cmd.RowVersion = [9, 9, 9, 9];

        var result = await _handler.Handle(cmd, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        _repo.DidNotReceive().Update(Arg.Any<UserGroup>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
