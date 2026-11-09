using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands.UserGroup;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// The most directly exploitable of the four SetRolesAsync call sites: no TenantId spoofing
/// is even needed here, just an existing group id the caller can already manage.
/// </summary>
public sealed class SetGroupRolesCommandHandlerTests
{
    private readonly IUserGroupRepository _repo = Substitute.For<IUserGroupRepository>();
    private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly Core.Application.Abstractions.IIdEncryptionService _idEncryption =
        Substitute.For<Core.Application.Abstractions.IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly SetGroupRolesCommandHandler _handler;

    private static readonly Guid GroupId = Guid.NewGuid();
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid RoleId = Guid.NewGuid();

    public SetGroupRolesCommandHandlerTests()
    {
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        _l.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());

        _idEncryption.TryDecrypt("group-id").Returns(GroupId);
        _idEncryption.TryDecrypt("role-id").Returns(RoleId);
        _repo
            .GetByIdAsync(GroupId, Arg.Any<CancellationToken>())
            .Returns(
                new UserGroup
                {
                    Id = GroupId,
                    TenantId = TenantId,
                    NameEn = "G",
                    NameAr = "G",
                }
            );
        // Default: caller bypasses the new RoleAssignabilityGuard priority/permission-escalation
        // check so pre-existing tests below (which predate that check) keep testing only what
        // they were written to test. Tests that target the new escalation checks override this.
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.HasPermissionForTenant(Arg.Any<string>(), Arg.Any<Guid?>()).Returns(true);

        _handler = new SetGroupRolesCommandHandler(
            _repo,
            _roleRepository,
            _adminRepository,
            _currentUser,
            _idEncryption,
            _l
        );
    }

    private static SetGroupRolesCommand BuildCommand() => new("group-id", ["role-id"]);

    [Fact]
    public async Task Handle_SameTenantRole_RolesSet()
    {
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
        await _repo
            .Received(1)
            .SetRolesAsync(
                GroupId,
                Arg.Is<IEnumerable<Guid>>(ids => ids.Contains(RoleId)),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_NonProtectedCallerCannotChangeRolesOnSystemGroup()
    {
        _repo
            .GetByIdAsync(GroupId, Arg.Any<CancellationToken>())
            .Returns(
                new UserGroup
                {
                    Id = GroupId,
                    TenantId = null,
                    NameEn = "System",
                    NameAr = "System",
                }
            );
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.HasPermissionForTenant("user_groups.update", (Guid?)null).Returns(false);

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _repo
            .DidNotReceive()
            .SetRolesAsync(
                Arg.Any<Guid>(),
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_SystemSuperAdminRole_Rejected_RolesNotSet()
    {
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

        result
            .IsSuccess.Should()
            .BeFalse("SYSTEM_SUPER_ADMIN must never be linkable via group management");
        await _repo
            .DidNotReceive()
            .SetRolesAsync(
                Arg.Any<Guid>(),
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ForeignTenantRole_Rejected()
    {
        var foreignTenantId = Guid.NewGuid();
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

        result
            .IsSuccess.Should()
            .BeFalse("a role belonging to a different tenant must not be linkable");
        await _repo
            .DidNotReceive()
            .SetRolesAsync(
                Arg.Any<Guid>(),
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_NonexistentRole_Rejected()
    {
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role>());

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _repo
            .DidNotReceive()
            .SetRolesAsync(
                Arg.Any<Guid>(),
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// FIX 1: RoleAssignabilityGuard now also enforces AssignRoleToAdminCommandHandler's
    /// priority-based escalation check. A caller whose own best active role priority is not
    /// strictly better than the role being linked to the group must be rejected.
    /// </summary>
    [Fact]
    public async Task Handle_CallerRolePriorityInsufficient_Rejected_RolesNotSet()
    {
        var callerAdminId = Guid.NewGuid();
        var callerRoleId = Guid.NewGuid();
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
                new Admin
                {
                    Id = callerAdminId,
                    Username = "caller",
                    Email = "caller@example.test",
                    AdminRoles =
                    [
                        new AdminRole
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

        result
            .IsSuccess.Should()
            .BeFalse(
                "a caller cannot link a role whose priority is equal to their own best priority"
            );
        await _repo
            .DidNotReceive()
            .SetRolesAsync(
                Arg.Any<Guid>(),
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// FIX 1: permission-subset half of the escalation check -- a caller with sufficient
    /// priority headroom but who lacks a permission the target role grants must still be
    /// rejected.
    /// </summary>
    [Fact]
    public async Task Handle_CallerLacksPermissionGrantedByRole_Rejected_RolesNotSet()
    {
        var callerAdminId = Guid.NewGuid();
        var callerRoleId = Guid.NewGuid();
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
                new Admin
                {
                    Id = callerAdminId,
                    Username = "caller",
                    Email = "caller@example.test",
                    AdminRoles =
                    [
                        new AdminRole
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

        result
            .IsSuccess.Should()
            .BeFalse("a caller cannot link a role bearing a permission they do not already hold");
        await _repo
            .DidNotReceive()
            .SetRolesAsync(
                Arg.Any<Guid>(),
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// FIX 1: a caller who legitimately outranks the role AND already holds every permission it
    /// grants must succeed -- the new checks must not over-block.
    /// </summary>
    [Fact]
    public async Task Handle_CallerHasSufficientPriorityAndPermissions_RolesSet()
    {
        var callerAdminId = Guid.NewGuid();
        var callerRoleId = Guid.NewGuid();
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
                new Admin
                {
                    Id = callerAdminId,
                    Username = "caller",
                    Email = "caller@example.test",
                    AdminRoles =
                    [
                        new AdminRole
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
    }

    /// <summary>
    /// FIX 1: System Protected Admin bypasses both new checks entirely -- even though the caller
    /// here has NO roles/permissions of their own (which would otherwise fail both checks).
    /// </summary>
    [Fact]
    public async Task Handle_SystemProtectedAdminCaller_BypassesPriorityAndPermissionChecks_RolesSet()
    {
        var callerAdminId = Guid.NewGuid();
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
                new Admin
                {
                    Id = callerAdminId,
                    Username = "caller",
                    Email = "caller@example.test",
                }
            );

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result
            .IsSuccess.Should()
            .BeTrue("System Protected Admin bypasses the priority/permission escalation checks");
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
}
