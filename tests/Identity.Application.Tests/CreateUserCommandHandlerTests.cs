using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Commands.User;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class CreateUserCommandHandlerTests
{
    private readonly IUserRepository _adminRepository = Substitute.For<IUserRepository>();
    private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
    private readonly IUserGroupRepository _userGroupRepository =
        Substitute.For<IUserGroupRepository>();
    private readonly ITenantRepository _tenantRepository = Substitute.For<ITenantRepository>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly ITenantPasswordValidator _passwordValidator =
        Substitute.For<ITenantPasswordValidator>();
    private readonly ITenantQuotaService _quotaService = Substitute.For<ITenantQuotaService>();
    private readonly IDataScopeService _dataScopeService = Substitute.For<IDataScopeService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly ITenantUrlResolver _urlResolver = Substitute.For<ITenantUrlResolver>();
    private readonly ILogger<CreateUserCommandHandler> _logger = Substitute.For<
        ILogger<CreateUserCommandHandler>
    >();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    public CreateUserCommandHandlerTests()
    {
        _emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(_emailSender);
        // Default: caller bypasses the new RoleAssignabilityGuard priority/permission-escalation
        // check (see AssignRoleToAdminCommandHandler's identical bypass) so pre-existing tests in
        // this file -- which predate that check and don't set up caller role/permission data --
        // keep exercising only what they were written to test. Tests below that specifically
        // target the new escalation checks override this back to false.
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        // Default: unrestricted (platform) data scope. NSubstitute auto-defaults an unconfigured
        // IReadOnlyList<T>? call to an EMPTY list, not null -- without this, FIX 2's new
        // TenantId==null branch (which now calls this for the first time whenever TenantId isn't
        // supplied) would misread "no setup" as "scope-restricted" and reject every such test.
        // Mirrors CreateUserGroupCommandHandlerTests' identical default for the same reason.
        _dataScopeService
            .GetAccessibleTenantIdsAsync("users.create", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
        _urlResolver
            .GetPlatformUrl(Arg.Any<string>())
            .Returns("https://scripe.admin.scripe.org/setup-account#token=t");
        _urlResolver
            .GetTenantUrlAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns("https://acme.admin.scripe.org/setup-account#token=t");
    }

    [Fact]
    public async Task Handle_ShouldBatchValidateRolesAndGroupsAndCollapseDuplicateAssignments()
    {
        var roleId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var groupId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        global::Identity.Domain.Entities.User? createdAdmin = null;
        IReadOnlyList<Guid>? requestedRoleIds = null;
        IReadOnlyList<Guid>? requestedGroupIds = null;

        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _idEncryption.TryDecrypt("group-token").Returns(groupId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("admin-token");
        _passwordHasher.Hash("P@ssw0rd!").Returns("hashed-password");
        _passwordValidator
            .ValidateAsync("P@ssw0rd!", null, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _adminRepository
            .UsernameExistsAsync("system_admin", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _adminRepository
            .GetByEmailAsync("admin@example.test", null, Arg.Any<CancellationToken>())
            .Returns((global::Identity.Domain.Entities.User?)null);
        // request.TenantId defaults to null (system-level admin) in this test, so the
        // referenced role/group must also be global (TenantId = null) to pass the new
        // RoleAssignabilityGuard tenant-compatibility check.
        _roleRepository
            .GetByIdsAsync(
                Arg.Do<IEnumerable<Guid>>(ids => requestedRoleIds = ids.ToArray()),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<Role>
                {
                    new()
                    {
                        Id = roleId,
                        Code = "SOME_ROLE",
                        TenantId = null,
                    },
                }
            );
        _userGroupRepository
            .GetByIdWithDetailsAsync(groupId, Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                requestedGroupIds = new[] { call.Arg<Guid>() };
                return new Identity.Domain.Entities.UserGroup
                {
                    Id = groupId,
                    TenantId = null,
                    NameEn = "G",
                    NameAr = "G",
                };
            });
        _adminRepository
            .AddAsync(
                Arg.Do<global::Identity.Domain.Entities.User>(admin => createdAdmin = admin),
                Arg.Any<CancellationToken>()
            )
            .Returns(call => Task.FromResult(call.Arg<global::Identity.Domain.Entities.User>()));
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<string>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<Func<CancellationToken, Task<Result<string>>>>()
                    .Invoke(CancellationToken.None)
            );

        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateUserCommand(
                Username: "admin",
                FirstName: "Ada",
                LastName: "Lovelace",
                PhoneNumber: null,
                Email: "admin@example.test",
                Notes: null,
                RoleIds: ["role-token", "role-token"],
                UserGroupIds: ["group-token", "group-token"]
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("admin-token");
        requestedRoleIds.Should().BeEquivalentTo(new[] { roleId });
        requestedGroupIds.Should().BeEquivalentTo(new[] { groupId });
        createdAdmin.Should().NotBeNull();
        createdAdmin!.UserRoles.Should().ContainSingle();
        createdAdmin.UserRoles.Single().RoleId.Should().Be(roleId);
        createdAdmin.UserGroupMemberships.Should().ContainSingle();
        createdAdmin.UserGroupMemberships.Single().UserGroupId.Should().Be(groupId);
    }

    /// <summary>
    /// Direct admin-role assignment during creation had no protection at all: SYSTEM_SUPER_ADMIN
    /// has TenantId=null, so it always resolves as "existing" through the ambient tenant filter
    /// regardless of the caller's own scope, and the handler never checked the role's Code.
    /// </summary>
    [Fact]
    public async Task Handle_SystemSuperAdminRoleId_Rejected_AdminNotCreated()
    {
        var roleId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _passwordHasher.Hash("P@ssw0rd!").Returns("hashed-password");
        _passwordValidator
            .ValidateAsync("P@ssw0rd!", null, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _adminRepository
            .UsernameExistsAsync("system_admin", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<Role>
                {
                    new()
                    {
                        Id = roleId,
                        Code = "SYSTEM_SUPER_ADMIN",
                        TenantId = null,
                    },
                }
            );

        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateUserCommand(
                Username: "admin",
                FirstName: "Ada",
                LastName: "Lovelace",
                PhoneNumber: null,
                Email: "admin@example.test",
                Notes: null,
                RoleIds: ["role-token"],
                UserGroupIds: null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _adminRepository
            .DidNotReceive()
            .AddAsync(
                Arg.Any<global::Identity.Domain.Entities.User>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_RoleBelongsToDifferentTenant_Rejected_AdminNotCreated()
    {
        var tenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        var roleId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _idEncryption.TryDecrypt("tenant-token").Returns(tenantId);
        _passwordHasher.Hash("P@ssw0rd!").Returns("hashed-password");
        _passwordValidator
            .ValidateAsync("P@ssw0rd!", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _adminRepository
            .UsernameExistsAsync(Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(false);
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<Role>
                {
                    new()
                    {
                        Id = roleId,
                        Code = "TENANT_ROLE",
                        TenantId = foreignTenantId,
                    },
                }
            );

        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateUserCommand(
                Username: "admin",
                FirstName: "Ada",
                LastName: "Lovelace",
                PhoneNumber: null,
                Email: "admin@example.test",
                Notes: null,
                RoleIds: ["role-token"],
                UserGroupIds: null,
                TenantId: tenantId
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _adminRepository
            .DidNotReceive()
            .AddAsync(
                Arg.Any<global::Identity.Domain.Entities.User>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// FIX 1: RoleAssignabilityGuard now also enforces AssignRoleToAdminCommandHandler's
    /// priority-based escalation check for RoleIds attached at admin-creation time. A caller
    /// whose own best (lowest-number) active role priority is not STRICTLY better than the role
    /// they're attaching must be rejected -- equal priority included.
    /// </summary>
    [Fact]
    public async Task Handle_CallerRolePriorityInsufficient_Rejected_AdminNotCreated()
    {
        var roleId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var callerAdminId = Guid.NewGuid();
        var callerRoleId = Guid.NewGuid();

        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _passwordHasher.Hash("P@ssw0rd!").Returns("hashed-password");
        _passwordValidator
            .ValidateAsync("P@ssw0rd!", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _adminRepository
            .UsernameExistsAsync(Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(false);
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<Role>
                {
                    new()
                    {
                        Id = roleId,
                        Code = "SOME_ROLE",
                        TenantId = null,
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
                    UserRoles =
                    [
                        new UserRole
                        {
                            Id = Guid.NewGuid(),
                            UserId = callerAdminId,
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

        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateUserCommand(
                Username: "admin",
                FirstName: "Ada",
                LastName: "Lovelace",
                PhoneNumber: null,
                Email: "admin@example.test",
                Notes: null,
                RoleIds: ["role-token"],
                UserGroupIds: null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _adminRepository
            .DidNotReceive()
            .AddAsync(
                Arg.Any<global::Identity.Domain.Entities.User>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// FIX 1: permission-subset half of the escalation check -- a caller with sufficient
    /// priority headroom but who lacks a permission the target role grants must still be
    /// rejected, exactly like AssignRoleToAdminCommandHandler.
    /// </summary>
    [Fact]
    public async Task Handle_CallerLacksPermissionGrantedByRole_Rejected_AdminNotCreated()
    {
        var roleId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var callerAdminId = Guid.NewGuid();
        var callerRoleId = Guid.NewGuid();

        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _passwordHasher.Hash("P@ssw0rd!").Returns("hashed-password");
        _passwordValidator
            .ValidateAsync("P@ssw0rd!", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _adminRepository
            .UsernameExistsAsync(Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(false);
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<Role>
                {
                    new()
                    {
                        Id = roleId,
                        Code = "SOME_ROLE",
                        TenantId = null,
                        Priority = 20,
                    },
                }
            );
        _roleRepository
            .GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(
                new Role
                {
                    Id = roleId,
                    Code = "SOME_ROLE",
                    TenantId = null,
                    Priority = 20,
                    RolePermissions =
                    [
                        new RolePermission
                        {
                            Permission = new Permission { Resource = "users", Action = "create" },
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
                    UserRoles =
                    [
                        new UserRole
                        {
                            Id = Guid.NewGuid(),
                            UserId = callerAdminId,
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

        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateUserCommand(
                Username: "admin",
                FirstName: "Ada",
                LastName: "Lovelace",
                PhoneNumber: null,
                Email: "admin@example.test",
                Notes: null,
                RoleIds: ["role-token"],
                UserGroupIds: null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _adminRepository
            .DidNotReceive()
            .AddAsync(
                Arg.Any<global::Identity.Domain.Entities.User>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// FIX 1: a caller who legitimately outranks the role (strictly better priority) AND already
    /// holds every permission it grants must succeed -- the new checks must not over-block.
    /// </summary>
    [Fact]
    public async Task Handle_CallerHasSufficientPriorityAndPermissions_AdminCreated()
    {
        var roleId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var callerAdminId = Guid.NewGuid();
        var callerRoleId = Guid.NewGuid();
        global::Identity.Domain.Entities.User? createdAdmin = null;

        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("admin-token");
        _passwordHasher.Hash("P@ssw0rd!").Returns("hashed-password");
        _passwordValidator
            .ValidateAsync("P@ssw0rd!", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _adminRepository
            .UsernameExistsAsync(Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(false);
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<Role>
                {
                    new()
                    {
                        Id = roleId,
                        Code = "SOME_ROLE",
                        TenantId = null,
                        Priority = 20,
                    },
                }
            );
        _roleRepository
            .GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(
                new Role
                {
                    Id = roleId,
                    Code = "SOME_ROLE",
                    TenantId = null,
                    Priority = 20,
                    RolePermissions =
                    [
                        new RolePermission
                        {
                            Permission = new Permission { Resource = "users", Action = "create" },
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
                    UserRoles =
                    [
                        new UserRole
                        {
                            Id = Guid.NewGuid(),
                            UserId = callerAdminId,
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
                                            Resource = "users",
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
        _adminRepository
            .AddAsync(
                Arg.Do<global::Identity.Domain.Entities.User>(admin => createdAdmin = admin),
                Arg.Any<CancellationToken>()
            )
            .Returns(call => Task.FromResult(call.Arg<global::Identity.Domain.Entities.User>()));
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<string>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<Func<CancellationToken, Task<Result<string>>>>()
                    .Invoke(CancellationToken.None)
            );

        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateUserCommand(
                Username: "admin",
                FirstName: "Ada",
                LastName: "Lovelace",
                PhoneNumber: null,
                Email: "admin@example.test",
                Notes: null,
                RoleIds: ["role-token"],
                UserGroupIds: null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        createdAdmin.Should().NotBeNull();
        createdAdmin!.UserRoles.Single().RoleId.Should().Be(roleId);
    }

    /// <summary>
    /// FIX 1: System Protected Admin bypasses both new checks entirely, exactly like
    /// AssignRoleToAdminCommandHandler -- even though the caller here has NO roles/permissions
    /// of their own (which would otherwise fail both the priority and permission checks).
    /// </summary>
    [Fact]
    public async Task Handle_SystemProtectedAdminCaller_BypassesPriorityAndPermissionChecks_AdminCreated()
    {
        var roleId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var callerAdminId = Guid.NewGuid();
        global::Identity.Domain.Entities.User? createdAdmin = null;

        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("admin-token");
        _passwordHasher.Hash("P@ssw0rd!").Returns("hashed-password");
        _passwordValidator
            .ValidateAsync("P@ssw0rd!", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _adminRepository
            .UsernameExistsAsync(Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(false);
        // A very high-privilege, permission-heavy role -- would fail both the priority AND
        // permission checks below if the escalation check weren't bypassed.
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<Role>
                {
                    new()
                    {
                        Id = roleId,
                        Code = "SOME_ROLE",
                        TenantId = null,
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
        _adminRepository
            .AddAsync(
                Arg.Do<global::Identity.Domain.Entities.User>(admin => createdAdmin = admin),
                Arg.Any<CancellationToken>()
            )
            .Returns(call => Task.FromResult(call.Arg<global::Identity.Domain.Entities.User>()));
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<string>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<Func<CancellationToken, Task<Result<string>>>>()
                    .Invoke(CancellationToken.None)
            );

        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateUserCommand(
                Username: "admin",
                FirstName: "Ada",
                LastName: "Lovelace",
                PhoneNumber: null,
                Email: "admin@example.test",
                Notes: null,
                RoleIds: ["role-token"],
                UserGroupIds: null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        createdAdmin.Should().NotBeNull();
        await _roleRepository
            .DidNotReceive()
            .GetWithPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// FIX 2: the scope/quota check block was entirely skipped when request.TenantId was null,
    /// so a data-scope-restricted caller (accessibleTenantIds != null) could submit TenantId=null
    /// and create a global/system-level admin (IsSuperAdmin=true, TenantId=null) with zero
    /// rejection. Mirrors CreateUserGroupCommandHandler's equivalent guard.
    /// </summary>
    [Fact]
    public async Task Handle_ScopeRestrictedCallerRequestsGlobalAdmin_Rejected_AdminNotCreated()
    {
        _passwordValidator
            .ValidateAsync("P@ssw0rd!", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _dataScopeService
            .GetAccessibleTenantIdsAsync("users.create", Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { Guid.NewGuid() }); // restricted (not unrestricted/null) scope

        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateUserCommand(
                Username: "admin",
                FirstName: "Ada",
                LastName: "Lovelace",
                PhoneNumber: null,
                Email: "admin@example.test",
                Notes: null,
                RoleIds: ["irrelevant-role-token"],
                UserGroupIds: null,
                TenantId: null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _adminRepository
            .DidNotReceive()
            .AddAsync(
                Arg.Any<global::Identity.Domain.Entities.User>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// A group's linked roles grant their full permission set to every member (indirect
    /// escalation route). Attaching a brand-new admin straight to a group carrying a role the
    /// caller couldn't assign directly must be rejected the same way ValidateRoleIdsAsync
    /// rejects it for a direct RoleIds entry.
    /// </summary>
    [Fact]
    public async Task Handle_UserGroupGrantsRoleCallerCannotAssign_Rejected_AdminNotCreated()
    {
        var groupId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var groupRoleId = Guid.NewGuid();
        var callerAdminId = Guid.NewGuid();

        _idEncryption.TryDecrypt("group-token").Returns(groupId);
        _passwordHasher.Hash("P@ssw0rd!").Returns("hashed-password");
        _passwordValidator
            .ValidateAsync("P@ssw0rd!", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _adminRepository
            .UsernameExistsAsync(Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(false);
        _userGroupRepository
            .GetByIdWithDetailsAsync(groupId, Arg.Any<CancellationToken>())
            .Returns(
                new Identity.Domain.Entities.UserGroup
                {
                    Id = groupId,
                    TenantId = null,
                    NameEn = "G",
                    NameAr = "G",
                    UserGroupRoles =
                    [
                        new UserGroupRole
                        {
                            UserGroupId = groupId,
                            RoleId = groupRoleId,
                            Role = new Role
                            {
                                Id = groupRoleId,
                                Code = "PRIVILEGED_ROLE",
                                TenantId = null,
                                Priority = 0,
                            },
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
                }
            );

        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateUserCommand(
                Username: "admin",
                FirstName: "Ada",
                LastName: "Lovelace",
                PhoneNumber: null,
                Email: "admin@example.test",
                Notes: null,
                RoleIds: null,
                UserGroupIds: ["group-token"]
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _adminRepository
            .DidNotReceive()
            .AddAsync(
                Arg.Any<global::Identity.Domain.Entities.User>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Positive counterpart: a group whose linked role IS within the caller's own priority and
    /// permission range must still succeed -- the new check must not over-block legitimate use.
    /// </summary>
    [Fact]
    public async Task Handle_UserGroupGrantsRoleCallerCanAssign_AdminCreated()
    {
        var groupId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var groupRoleId = Guid.NewGuid();
        var callerAdminId = Guid.NewGuid();
        var callerRoleId = Guid.NewGuid();
        global::Identity.Domain.Entities.User? createdAdmin = null;

        _idEncryption.TryDecrypt("group-token").Returns(groupId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("admin-token");
        _passwordHasher.Hash("P@ssw0rd!").Returns("hashed-password");
        _passwordValidator
            .ValidateAsync("P@ssw0rd!", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _adminRepository
            .UsernameExistsAsync(Arg.Any<string>(), null, Arg.Any<CancellationToken>())
            .Returns(false);
        _userGroupRepository
            .GetByIdWithDetailsAsync(groupId, Arg.Any<CancellationToken>())
            .Returns(
                new Identity.Domain.Entities.UserGroup
                {
                    Id = groupId,
                    TenantId = null,
                    NameEn = "G",
                    NameAr = "G",
                    UserGroupRoles =
                    [
                        new UserGroupRole
                        {
                            UserGroupId = groupId,
                            RoleId = groupRoleId,
                            Role = new Role
                            {
                                Id = groupRoleId,
                                Code = "SOME_ROLE",
                                TenantId = null,
                                Priority = 20,
                            },
                        },
                    ],
                }
            );
        _roleRepository
            .GetWithPermissionsAsync(groupRoleId, Arg.Any<CancellationToken>())
            .Returns(
                new Role
                {
                    Id = groupRoleId,
                    Code = "SOME_ROLE",
                    TenantId = null,
                    Priority = 20,
                    RolePermissions =
                    [
                        new RolePermission
                        {
                            Permission = new Permission { Resource = "users", Action = "create" },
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
                    UserRoles =
                    [
                        new UserRole
                        {
                            Id = Guid.NewGuid(),
                            UserId = callerAdminId,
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
                                            Resource = "users",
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
        _adminRepository
            .AddAsync(
                Arg.Do<global::Identity.Domain.Entities.User>(admin => createdAdmin = admin),
                Arg.Any<CancellationToken>()
            )
            .Returns(call => Task.FromResult(call.Arg<global::Identity.Domain.Entities.User>()));
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<string>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<Func<CancellationToken, Task<Result<string>>>>()
                    .Invoke(CancellationToken.None)
            );

        var handler = CreateHandler();

        var result = await handler.Handle(
            new CreateUserCommand(
                Username: "admin",
                FirstName: "Ada",
                LastName: "Lovelace",
                PhoneNumber: null,
                Email: "admin@example.test",
                Notes: null,
                RoleIds: null,
                UserGroupIds: ["group-token"]
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        createdAdmin.Should().NotBeNull();
        createdAdmin!.UserGroupMemberships.Single().UserGroupId.Should().Be(groupId);
    }

    [Fact]
    public async Task Handle_WhenSendSetupEmailTrue_ResolvesTenantUrlInScopeAndQueuesAccountSetupEmail()
    {
        var tenantId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        global::Identity.Domain.Entities.User? createdAdmin = null;
        EmailMessage? queuedMessage = null;
        var emailQueue = Substitute.For<IEmailQueue>();
        emailQueue
            .QueueEmailAsync(
                Arg.Do<EmailMessage>(m => queuedMessage = m),
                Arg.Any<CancellationToken>()
            )
            .Returns(ValueTask.CompletedTask);

        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-admin");
        _tenantRepository
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Code = "AHLY",
                    Name = "Al-Ahly SC",
                    IsActive = true,
                }
            );
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<Role>
                {
                    new()
                    {
                        Id = roleId,
                        Code = "MANAGER",
                        NameEn = "Manager",
                        NameAr = "Manager",
                        TenantId = tenantId,
                    },
                }
            );
        _adminRepository
            .UsernameExistsAsync("AHLY_coach", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _adminRepository
            .GetByEmailAsync("Invite@Ahly.Test", tenantId, Arg.Any<CancellationToken>())
            .Returns((global::Identity.Domain.Entities.User?)null);
        _quotaService
            .CanCreateAdminAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _adminRepository
            .AddAsync(
                Arg.Do<global::Identity.Domain.Entities.User>(a => createdAdmin = a),
                Arg.Any<CancellationToken>()
            )
            .Returns(call => Task.FromResult(call.Arg<global::Identity.Domain.Entities.User>()));
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<string>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<Func<CancellationToken, Task<Result<string>>>>()
                    .Invoke(CancellationToken.None)
            );
        _urlResolver
            .GetTenantUrlAsync(
                tenantId,
                "AHLY",
                Arg.Is<string>(p => p.StartsWith("setup-account#token=", StringComparison.Ordinal)),
                Arg.Any<CancellationToken>()
            )
            .Returns("https://ahly.scripe.org/setup-account#token=resolved");

        var handler = CreateHandler(emailQueue);
        var result = await handler.Handle(
            new CreateUserCommand(
                Username: "coach",
                FirstName: "Marcel",
                LastName: "Koller",
                PhoneNumber: null,
                Email: "  Invite@Ahly.Test  ",
                Notes: null,
                RoleIds: ["role-token"],
                UserGroupIds: null,
                TenantId: tenantId
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        createdAdmin.Should().NotBeNull();
        createdAdmin!.Email.Should().Be("Invite@Ahly.Test");
        createdAdmin.IsAccountActivated.Should().BeFalse();
        createdAdmin.AccountSetupTokenHash.Should().NotBeNullOrWhiteSpace();
        queuedMessage.Should().NotBeNull();
        queuedMessage!.To.Should().Be("invite@ahly.test");
        queuedMessage.TemplateName.Should().Be("AccountSetup");
        queuedMessage.SenderRole.Should().Be(EmailSenderRole.Support);
        queuedMessage
            .TemplateData!["SetupUrl"]
            .Should()
            .Be("https://ahly.scripe.org/setup-account#token=resolved");
        queuedMessage.TemplateData["TenantName"].Should().Be("Al-Ahly SC");
    }

    [Fact]
    public async Task ValidatorAndHandler_WhenEmailMissingOrInvalid_RejectsRequest()
    {
        var validator = new CreateUserCommandValidator();
        var missingEmailCmd = new CreateUserCommand(
            Username: "coach",
            FirstName: "Test",
            LastName: "Admin",
            PhoneNumber: null,
            Email: "   ",
            Notes: null,
            RoleIds: ["role-token"],
            UserGroupIds: null
        );

        var validation = validator.Validate(missingEmailCmd);
        validation.IsValid.Should().BeFalse();
        validation.Errors.Should().Contain(e => e.PropertyName == nameof(CreateUserCommand.Email));

        var handler = CreateHandler();
        var handlerResult = await handler.Handle(missingEmailCmd, CancellationToken.None);
        handlerResult.IsFailure.Should().BeTrue();
        handlerResult.Error.Code.Should().Be(ErrorCodes.Required);
    }

    [Fact]
    public async Task Handle_WhenTenantDoesNotExist_ReturnsNotFoundError()
    {
        var missingTenantId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<Role>
                {
                    new()
                    {
                        Id = roleId,
                        Code = "MANAGER",
                        NameEn = "Manager",
                        NameAr = "Manager",
                        TenantId = missingTenantId,
                    },
                }
            );
        _tenantRepository
            .GetByIdAsync(missingTenantId, Arg.Any<CancellationToken>())
            .Returns((Tenant?)null);

        var handler = CreateHandler();
        var result = await handler.Handle(
            new CreateUserCommand(
                Username: "orphan",
                FirstName: "Orphan",
                LastName: "Admin",
                PhoneNumber: null,
                Email: "orphan@example.test",
                Notes: null,
                RoleIds: ["role-token"],
                UserGroupIds: null,
                TenantId: missingTenantId
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    private CreateUserCommandHandler CreateHandler(IEmailQueue? emailQueue = null)
    {
        return new CreateUserCommandHandler(
            _adminRepository,
            _roleRepository,
            _userGroupRepository,
            _tenantRepository,
            _passwordHasher,
            _idEncryption,
            _unitOfWork,
            _passwordValidator,
            Substitute.For<IPasswordMutationService>(),
            _quotaService,
            _dataScopeService,
            _currentUser,
            _emailSender,
            _urlResolver,
            Microsoft.Extensions.Options.Options.Create(new TenancySettings()),
            _logger,
            _localizer,
            emailQueue
        );
    }
}
