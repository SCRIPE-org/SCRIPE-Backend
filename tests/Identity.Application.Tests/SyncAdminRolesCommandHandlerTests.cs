using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Admin;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class SyncAdminRolesCommandHandlerTests
{
    // The null-tenant ownership guard (SyncAdminRolesCommandHandler's own TenantId.HasValue
    // check, immediately after loading the target admin) now refuses a caller with no tenant
    // claim unless IsSystemProtectedAdmin is true. Setting that flag instead of a matching
    // TenantId is wrong for the tests below: RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync
    // short-circuits to Result.Success() the instant IsSystemProtectedAdmin is true (see its own
    // first line), which would skip the exact priority/permission-subset comparison these tests
    // exist to exercise and silently break their GetWithPermissionsAsync/priority assertions. So
    // both the caller and the target admin get a real, matching TenantId instead -- an ordinary
    // same-tenant sync, which is what every test in this file actually models.
    private static readonly Guid TenantA = Guid.NewGuid();

    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDataScopeService _dataScopeService = Substitute.For<IDataScopeService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IRoleAuditService _auditService = Substitute.For<IRoleAuditService>();
    private readonly ITenantGuardianService _guardianService =
        Substitute.For<ITenantGuardianService>();
    private readonly IAdminPermissionCache _permissionCache =
        Substitute.For<IAdminPermissionCache>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    [Fact]
    public async Task Handle_ShouldBatchLoadRolesAndCollapseDuplicateAssignments()
    {
        var adminId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var currentAdminId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var roleId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var callerRoleId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        IReadOnlyList<Guid>? requestedRoleIds = null;
        IReadOnlyList<AdminRole>? insertedRoles = null;
        // Priority 10, no permissions — the role being synced onto the target admin.
        var role = new Role
        {
            Id = roleId,
            Code = "TENANT_ADMIN",
            NameEn = "Tenant Admin",
            NameAr = "Tenant Admin",
            Priority = 10,
            TenantId = TenantA,
        };
        // Priority 5 (strictly higher privilege — lower number) — the caller's own role, so
        // the privilege-escalation check (RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync,
        // priority <= is rejected) actually permits this sync. Assigning your own
        // equal-or-higher-priority role to someone else is deliberately rejected even when
        // permissions would otherwise match — see SyncAdminRolesCommandHandler / F-Identity-3.
        var callerRole = new Role
        {
            Id = callerRoleId,
            Code = "SUPER_TENANT_ADMIN",
            NameEn = "Super Tenant Admin",
            NameAr = "Super Tenant Admin",
            Priority = 5,
        };

        _idEncryption.TryDecrypt("admin-token").Returns(adminId);
        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _idEncryption.TryDecrypt("tenant-a-token").Returns(TenantA);
        _currentUser.Id.Returns(currentAdminId);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        // Real, matching tenant on both sides -- see the class-level comment on TenantA. A null
        // caller TenantId now hits the handler's null-tenant ownership branch and is refused
        // before any of this test's own arrangements are ever consulted.
        _currentUser.TenantId.Returns(TenantA);
        _currentUser.CanAccessTenant(TenantA).Returns(true);
        _dataScopeService
            .GetAccessibleTenantIdsAsync("admins.assign_roles", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([TenantA]));
        _adminRepository
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = adminId,
                    Username = "target",
                    Email = "target@example.test",
                    TenantId = TenantA,
                }
            );
        _adminRepository
            .GetWithRolesAsync(currentAdminId, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = currentAdminId,
                    Username = "current",
                    Email = "current@example.test",
                    AdminRoles =
                    [
                        new AdminRole
                        {
                            Id = Guid.NewGuid(),
                            AdminId = currentAdminId,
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
        _adminRepository
            .RemoveRolesByScopeAsync(adminId, TenantA, Arg.Any<CancellationToken>())
            .Returns(0);
        _adminRepository
            .AddRolesDirectAsync(
                Arg.Do<IEnumerable<AdminRole>>(roles => insertedRoles = roles.ToArray()),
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
            .RecalculateLastSuperAdminFlags(TenantA, Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        _auditService
            .LogAdminRolesSyncAsync(
                Arg.Any<AdminRolesSyncAuditEvent>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);

        var handler = CreateHandler();

        var result = await handler.Handle(
            new SyncAdminRolesCommand(
                "admin-token",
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
        insertedRoles![0].AdminId.Should().Be(adminId);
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
        _permissionCache.Received(1).InvalidateAdmin(adminId);
    }

    /// <summary>
    /// F-Identity-3 regression: SyncAdminRolesCommandHandler used to run its own inline
    /// priority-only check (strict `&lt;`, allowing equal-priority self-assignment, and no
    /// permission-subset check at all) instead of the shared, vetted
    /// RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync every other role-linking path
    /// uses. A caller could sync themselves or another admin into a role of their own exact
    /// priority tier that granted permissions they didn't already hold. Proves the fix: the
    /// same-priority assignment from the happy-path test above now fails, not succeeds.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldReject_WhenAssignedRolePriorityEqualsCallersBestPriority()
    {
        var adminId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var currentAdminId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var roleId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var role = new Role
        {
            Id = roleId,
            Code = "TENANT_ADMIN",
            NameEn = "Tenant Admin",
            NameAr = "Tenant Admin",
            Priority = 10,
            TenantId = TenantA,
        };

        _idEncryption.TryDecrypt("admin-token").Returns(adminId);
        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _idEncryption.TryDecrypt("tenant-a-token").Returns(TenantA);
        _currentUser.Id.Returns(currentAdminId);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.TenantId.Returns(TenantA);
        _currentUser.CanAccessTenant(TenantA).Returns(true);
        _dataScopeService
            .GetAccessibleTenantIdsAsync("admins.assign_roles", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([TenantA]));
        _adminRepository
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = adminId,
                    Username = "target",
                    Email = "target@example.test",
                    TenantId = TenantA,
                }
            );
        // Caller's own best role is the IDENTICAL priority (10) as the role being assigned.
        _adminRepository
            .GetWithRolesAsync(currentAdminId, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = currentAdminId,
                    Username = "current",
                    Email = "current@example.test",
                    AdminRoles =
                    [
                        new AdminRole
                        {
                            Id = Guid.NewGuid(),
                            AdminId = currentAdminId,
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
            new SyncAdminRolesCommand(
                "admin-token",
                [new RoleAssignmentDto("role-token", "tenant-a-token")],
                "tenant-a-token"
            ),
            CancellationToken.None
        );

        result
            .IsFailure.Should()
            .BeTrue(
                "assigning a role of the caller's own priority tier must be rejected, even before checking permissions"
            );
        await _adminRepository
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
        var adminId = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        _idEncryption.TryDecrypt("admin-token").Returns(adminId);
        _idEncryption.TryDecrypt("tenant-b-token").Returns(tenantB);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.TenantId.Returns(TenantA);
        _currentUser.CanAccessTenant(tenantB).Returns(true);
        _dataScopeService
            .GetAccessibleTenantIdsAsync("admins.assign_roles", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([TenantA]));
        _adminRepository
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = adminId,
                    Username = "shared-target",
                    Email = "shared@example.test",
                    TenantId = TenantA,
                    AdminRoles = [new AdminRole { TenantId = tenantB }],
                }
            );

        var result = await CreateHandler()
            .Handle(
                new SyncAdminRolesCommand("admin-token", [], "tenant-b-token"),
                CancellationToken.None
            );

        result.IsFailure.Should().BeTrue();
        await _unitOfWork
            .DidNotReceive()
            .ExecuteInTransactionAsync<Result<bool>>(
                Arg.Any<Func<CancellationToken, Task<Result<bool>>>>(),
                Arg.Any<CancellationToken>()
            );
        await _adminRepository
            .DidNotReceive()
            .RemoveRolesByScopeAsync(adminId, tenantB, Arg.Any<CancellationToken>());
    }

    private SyncAdminRolesCommandHandler CreateHandler()
    {
        return new SyncAdminRolesCommandHandler(
            _adminRepository,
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
