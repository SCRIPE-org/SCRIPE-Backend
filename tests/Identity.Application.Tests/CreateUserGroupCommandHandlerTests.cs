using AstraFlow.Mediator;
using AwesomeAssertions;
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
/// A tenant admin holding only the ordinary user_groups.create permission could previously
/// link ANY role -- including the seeded, TenantId=null SYSTEM_SUPER_ADMIN role -- to a new
/// group with zero validation, silently granting every member of that group full
/// system-super-admin permissions (see AdminRepository's GroupRoles projection). The endpoint
/// also accepted an explicit client-supplied TenantId with no data-scope check at all.
/// These tests cover the new UserGroupRoleAssignmentValidation guard and the new
/// IDataScopeService and target-tenant permission checks, added to close this gap.
/// </summary>
public sealed class CreateUserGroupCommandHandlerTests
{
    private readonly IUserGroupRepository _repo = Substitute.For<IUserGroupRepository>();
    private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly ITenantQuotaService _quotaService = Substitute.For<ITenantQuotaService>();
    private readonly IDataScopeService _dataScopeService = Substitute.For<IDataScopeService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly CreateUserGroupCommandHandler _handler;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid RoleId = Guid.NewGuid();

    public CreateUserGroupCommandHandlerTests()
    {
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        _l.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        _l["auth.forbidden"].Returns("Forbidden");

        _idEncryption.TryDecrypt("role-id").Returns(RoleId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => "encrypted-" + ci.Arg<Guid>());
        _dataScopeService
            .GetAccessibleTenantIdsAsync("user_groups.create", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null); // unrestricted (platform) scope by default
        _quotaService
            .CanCreateUserGroupAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<string>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<Func<CancellationToken, Task<Result<string>>>>()
                    .Invoke(CancellationToken.None)
            );
        // Default: caller bypasses the new RoleAssignabilityGuard priority/permission-escalation
        // check so pre-existing tests below (which predate that check) keep testing only what
        // they were written to test. Tests that target the new escalation checks override this.
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.HasPermissionForTenant(Arg.Any<string>(), Arg.Any<Guid?>()).Returns(true);

        _handler = new CreateUserGroupCommandHandler(
            _repo,
            _roleRepository,
            _adminRepository,
            _unitOfWork,
            _quotaService,
            _dataScopeService,
            _currentUser,
            _idEncryption,
            _l
        );
    }

    private static CreateUserGroupCommand BuildCommand(Guid? tenantId) =>
        new("Group EN", "Group AR", "GRP1", null, null, ["role-id"], tenantId);

    [Fact]
    public async Task Handle_SameTenantRole_GroupAndRoleCreated()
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

        var result = await _handler.Handle(BuildCommand(TenantId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _repo.Received(1).AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
        await _repo
            .Received(1)
            .SetRolesAsync(
                Arg.Any<Guid>(),
                Arg.Is<IEnumerable<Guid>>(ids => ids.Contains(RoleId)),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_SystemSuperAdminRole_Rejected_GroupNotCreated()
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

        var result = await _handler.Handle(BuildCommand(TenantId), CancellationToken.None);

        result
            .IsSuccess.Should()
            .BeFalse("SYSTEM_SUPER_ADMIN must never be linkable via group management");
        await _repo.DidNotReceive().AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
        await _repo
            .DidNotReceive()
            .SetRolesAsync(
                Arg.Any<Guid>(),
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ForeignTenantRole_Rejected_GroupNotCreated()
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

        var result = await _handler.Handle(BuildCommand(TenantId), CancellationToken.None);

        result
            .IsSuccess.Should()
            .BeFalse("a role belonging to a different tenant must not be linkable");
        await _repo.DidNotReceive().AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_TenantOutsideCallerScope_Rejected()
    {
        _dataScopeService
            .GetAccessibleTenantIdsAsync("user_groups.create", Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { Guid.NewGuid() }); // caller restricted to a DIFFERENT tenant

        var result = await _handler.Handle(BuildCommand(TenantId), CancellationToken.None);

        result
            .IsSuccess.Should()
            .BeFalse(
                "a scope-restricted caller must not create a group under an inaccessible tenant"
            );
        await _repo.DidNotReceive().AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_GlobalGroupRequestedByScopeRestrictedCaller_Rejected()
    {
        _dataScopeService
            .GetAccessibleTenantIdsAsync("user_groups.create", Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { TenantId }); // restricted (not unrestricted/null) scope

        var result = await _handler.Handle(BuildCommand(null), CancellationToken.None);

        result
            .IsSuccess.Should()
            .BeFalse("a scope-restricted caller must not create a global (TenantId=null) group");
        await _repo.DidNotReceive().AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_TenantlessCallerWithUnrestrictedScope_CannotCreateForArbitraryTenant()
    {
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.HasPermissionForTenant("user_groups.create", TenantId).Returns(false);

        var result = await _handler.Handle(BuildCommand(TenantId), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _repo.DidNotReceive().AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
        await _repo
            .DidNotReceive()
            .CodeExistsInTenantAsync(
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_NonProtectedCaller_CannotCreateSystemGroup()
    {
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.HasPermissionForTenant("user_groups.create", (Guid?)null).Returns(false);

        var result = await _handler.Handle(BuildCommand(null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _repo.DidNotReceive().AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ProtectedPlatformAdmin_CanCreateSystemGroup()
    {
        var command = new CreateUserGroupCommand(
            "System Group EN",
            "System Group AR",
            "SYSTEM_GROUP",
            null,
            null,
            [],
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _repo
            .Received(1)
            .AddAsync(
                Arg.Is<UserGroup>(group => group.TenantId == null),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// FIX 1: RoleAssignabilityGuard now also enforces AssignRoleToAdminCommandHandler's
    /// priority-based escalation check. A caller whose own best active role priority is not
    /// strictly better than the role being linked to the group must be rejected.
    /// </summary>
    [Fact]
    public async Task Handle_CallerRolePriorityInsufficient_Rejected_GroupNotCreated()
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

        var result = await _handler.Handle(BuildCommand(TenantId), CancellationToken.None);

        result
            .IsSuccess.Should()
            .BeFalse(
                "a caller cannot link a role whose priority is equal to their own best priority"
            );
        await _repo.DidNotReceive().AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// FIX 1: permission-subset half of the escalation check -- a caller with sufficient
    /// priority headroom but who lacks a permission the target role grants must still be
    /// rejected.
    /// </summary>
    [Fact]
    public async Task Handle_CallerLacksPermissionGrantedByRole_Rejected_GroupNotCreated()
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

        var result = await _handler.Handle(BuildCommand(TenantId), CancellationToken.None);

        result
            .IsSuccess.Should()
            .BeFalse("a caller cannot link a role bearing a permission they do not already hold");
        await _repo.DidNotReceive().AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// FIX 1: a caller who legitimately outranks the role AND already holds every permission it
    /// grants must succeed -- the new checks must not over-block.
    /// </summary>
    [Fact]
    public async Task Handle_CallerHasSufficientPriorityAndPermissions_GroupCreated()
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

        var result = await _handler.Handle(BuildCommand(TenantId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _repo.Received(1).AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// FIX 1: System Protected Admin bypasses both new checks entirely -- even though the caller
    /// here has NO roles/permissions of their own (which would otherwise fail both checks).
    /// </summary>
    [Fact]
    public async Task Handle_SystemProtectedAdminCaller_BypassesPriorityAndPermissionChecks_GroupCreated()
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

        var result = await _handler.Handle(BuildCommand(TenantId), CancellationToken.None);

        result
            .IsSuccess.Should()
            .BeTrue("System Protected Admin bypasses the priority/permission escalation checks");
        await _repo.Received(1).AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
        await _roleRepository
            .DidNotReceive()
            .GetWithPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}
