using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.User;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class SyncUserRolesCommandHandlerTests
{
    // The null-tenant ownership guard (SyncUserRolesCommandHandler's own TenantId.HasValue
    // check, immediately after loading the target user) now refuses a caller with no tenant
    // claim unless IsSystemProtectedUser is true. Setting that flag instead of a matching
    // TenantId is wrong for the tests below: RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync
    // short-circuits to Result.Success() the instant IsSystemProtectedUser is true (see its own
    // first line), which would skip the exact priority/permission-subset comparison these tests
    // exist to exercise and silently break their GetWithPermissionsAsync/priority assertions. So
    // both the caller and the target user get a real, matching TenantId instead -- an ordinary
    // same-tenant sync, which is what every test in this file actually models.
    private static readonly Guid TenantA = Guid.NewGuid();

    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDataScopeService _dataScopeService = Substitute.For<IDataScopeService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IRoleAuditService _auditService = Substitute.For<IRoleAuditService>();
    private readonly ITenantGuardianService _guardianService =
        Substitute.For<ITenantGuardianService>();
    private readonly IUserPermissionCache _permissionCache =
        Substitute.For<IUserPermissionCache>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    [Fact]
    public async Task Handle_ShouldBatchLoadRolesAndCollapseDuplicateAssignments()
    {
        var userId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var currentUserId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var roleId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var callerRoleId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        IReadOnlyList<Guid>? requestedRoleIds = null;
        IReadOnlyList<UserRole>? insertedRoles = null;
        // Priority 10, no permissions — the role being synced onto the target user.
        var role = new Role
        {
            Id = roleId,
            Code = "TENANT_USER",
            NameEn = "Tenant User",
            NameAr = "Tenant User",
            Priority = 10,
            TenantId = TenantA,
        };
        // Priority 5 (strictly higher privilege — lower number) — the caller's own role, so
        // the privilege-escalation check (RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync,
        // priority <= is rejected) actually permits this sync. Assigning your own
        // equal-or-higher-priority role to someone else is deliberately rejected even when
        // permissions would otherwise match — see SyncUserRolesCommandHandler / F-Identity-3.
        var callerRole = new Role
        {
            Id = callerRoleId,
            Code = "SUPER_TENANT_USER",
            NameEn = "Super Tenant User",
            NameAr = "Super Tenant User",
            Priority = 5,
        };

        _idEncryption.TryDecrypt("user-token").Returns(userId);
        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _idEncryption.TryDecrypt("tenant-a-token").Returns(TenantA);
        _currentUser.Id.Returns(currentUserId);
        _currentUser.IsSystemProtectedUser.Returns(false);
        // Real, matching tenant on both sides -- see the class-level comment on TenantA. A null
        // caller TenantId now hits the handler's null-tenant ownership branch and is refused
        // before any of this test's own arrangements are ever consulted.
        _currentUser.TenantId.Returns(TenantA);
        _currentUser.CanAccessTenant(TenantA).Returns(true);
        _dataScopeService
            .GetAccessibleTenantIdsAsync("users.assign_roles", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([TenantA]));
        _userRepository
            .GetWithRolesAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = userId,
                    Username = "target",
                    Email = "target@example.test",
                    TenantId = TenantA,
                }
            );
        _userRepository
            .GetWithRolesAsync(currentUserId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = currentUserId,
                    Username = "current",
                    Email = "current@example.test",
                    UserRoles =
                    [
                        new UserRole
                        {
                            Id = Guid.NewGuid(),
                            UserId = currentUserId,
                            RoleId = callerRoleId,
                            Role = callerRole,
                            IsActive = true,
                        },
                    ],
                }
            );
        _roleRepository
            .GetByIdsAsync(
                Arg.Do<IEnumerable<Guid>>(ids => requestedRoleIds = ids.ToArray()),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { role });
        _roleRepository.GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>()).Returns(role);
        _userRepository
            .RemoveRolesByScopeAsync(userId, TenantA, Arg.Any<CancellationToken>())
            .Returns(0);
        _userRepository
            .AddRolesDirectAsync(
                Arg.Do<IEnumerable<UserRole>>(roles => insertedRoles = roles.ToArray()),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<bool>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<Func<CancellationToken, Task<Result<bool>>>>()
                    .Invoke(CancellationToken.None)
            );
        _guardianService
            .RecalculateLastSuperUserFlags(TenantA, Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        _auditService
            .LogUserRolesSyncAsync(
                Arg.Any<UserRolesSyncAuditEvent>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);

        var handler = CreateHandler();

        var result = await handler.Handle(
            new SyncUserRolesCommand(
                "user-token",
                [
                    new RoleAssignmentDto("role-token", "tenant-a-token"),
                    new RoleAssignmentDto("role-token", "tenant-a-token"),
                ],
                "tenant-a-token"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        requestedRoleIds.Should().BeEquivalentTo(new[] { roleId });
        insertedRoles.Should().ContainSingle();
        insertedRoles![0].UserId.Should().Be(userId);
        insertedRoles[0].RoleId.Should().Be(roleId);
        await _roleRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        // The privilege-escalation check (RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync)
        // fetches each assigned role's permissions to run the subset check — this is the fix
        // for the bug this test used to (unintentionally) lock in, where the check was skipped
        // entirely. See the class-level comment on `role`/`callerRole` above.
        await _roleRepository
            .Received(1)
            .GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>());
        _permissionCache.Received(1).InvalidateUser(userId);
    }

    /// <summary>
    /// F-Identity-3 regression: SyncUserRolesCommandHandler used to run its own inline
    /// priority-only check (strict `&lt;`, allowing equal-priority self-assignment, and no
    /// permission-subset check at all) instead of the shared, vetted
    /// RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync every other role-linking path
    /// uses. A caller could sync themselves or another user into a role of their own exact
    /// priority tier that granted permissions they didn't already hold. Proves the fix: the
    /// same-priority assignment from the happy-path test above now fails, not succeeds.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldReject_WhenAssignedRolePriorityEqualsCallersBestPriority()
    {
        var userId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var currentUserId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var roleId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var role = new Role
        {
            Id = roleId,
            Code = "TENANT_USER",
            NameEn = "Tenant User",
            NameAr = "Tenant User",
            Priority = 10,
            TenantId = TenantA,
        };

        _idEncryption.TryDecrypt("user-token").Returns(userId);
        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _idEncryption.TryDecrypt("tenant-a-token").Returns(TenantA);
        _currentUser.Id.Returns(currentUserId);
        _currentUser.IsSystemProtectedUser.Returns(false);
        _currentUser.TenantId.Returns(TenantA);
        _currentUser.CanAccessTenant(TenantA).Returns(true);
        _dataScopeService
            .GetAccessibleTenantIdsAsync("users.assign_roles", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([TenantA]));
        _userRepository
            .GetWithRolesAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = userId,
                    Username = "target",
                    Email = "target@example.test",
                    TenantId = TenantA,
                }
            );
        // Caller's own best role is the IDENTICAL priority (10) as the role being assigned.
        _userRepository
            .GetWithRolesAsync(currentUserId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = currentUserId,
                    Username = "current",
                    Email = "current@example.test",
                    UserRoles =
                    [
                        new UserRole
                        {
                            Id = Guid.NewGuid(),
                            UserId = currentUserId,
                            RoleId = roleId,
                            Role = role,
                            IsActive = true,
                        },
                    ],
                }
            );
        _roleRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new[] { role });

        var handler = CreateHandler();

        var result = await handler.Handle(
            new SyncUserRolesCommand(
                "user-token",
                [new RoleAssignmentDto("role-token", "tenant-a-token")],
                "tenant-a-token"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        await _userRepository
            .DidNotReceive()
            .RemoveRolesByScopeAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldDenySyncOutsidePermissionScopeBeforeTransaction()
    {
        var userId = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        _idEncryption.TryDecrypt("user-token").Returns(userId);
        _idEncryption.TryDecrypt("tenant-b-token").Returns(tenantB);
        _currentUser.IsSystemProtectedUser.Returns(false);
        _currentUser.TenantId.Returns(TenantA);
        _currentUser.CanAccessTenant(tenantB).Returns(true);
        _dataScopeService
            .GetAccessibleTenantIdsAsync("users.assign_roles", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([TenantA]));
        _userRepository
            .GetWithRolesAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = userId,
                    Username = "shared-target",
                    Email = "shared@example.test",
                    TenantId = TenantA,
                    UserRoles = [new UserRole { TenantId = tenantB }],
                }
            );

        var result = await CreateHandler()
            .Handle(
                new SyncUserRolesCommand("user-token", [], "tenant-b-token"),
                CancellationToken.None
            );

        result.IsFailure.Should().BeTrue();
        await _unitOfWork
            .DidNotReceive()
            .ExecuteInTransactionAsync<Result<bool>>(
                Arg.Any<Func<CancellationToken, Task<Result<bool>>>>(),
                Arg.Any<CancellationToken>()
            );
        await _userRepository
            .DidNotReceive()
            .RemoveRolesByScopeAsync(userId, tenantB, Arg.Any<CancellationToken>());
    }

    private SyncUserRolesCommandHandler CreateHandler()
    {
        return new SyncUserRolesCommandHandler(
            _userRepository,
            _roleRepository,
            _idEncryption,
            _currentUser,
            _dataScopeService,
            _unitOfWork,
            _auditService,
            _guardianService,
            _permissionCache,
            _localizer
        );
    }
}
