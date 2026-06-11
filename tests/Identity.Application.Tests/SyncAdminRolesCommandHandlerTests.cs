
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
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
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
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
        IReadOnlyList<Guid>? requestedRoleIds = null;
        IReadOnlyList<AdminRole>? insertedRoles = null;
        var role = new Role
        {
            Id = roleId,
            Code = "TENANT_ADMIN",
            NameEn = "Tenant Admin",
            NameAr = "Tenant Admin",
            Priority = 10,
        };

        _idEncryption.TryDecrypt("admin-token").Returns(adminId);
        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _currentUser.Id.Returns(currentAdminId);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _adminRepository.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(new Admin { Id = adminId, Username = "target", Email = "target@example.test" });
        _adminRepository.GetWithRolesAsync(currentAdminId, Arg.Any<CancellationToken>())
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
            .GetByIdsAsync(
                Arg.Do<IEnumerable<Guid>>(ids => requestedRoleIds = ids.ToArray()),
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { role });
        _adminRepository.RemoveRolesByScopeAsync(adminId, null, Arg.Any<CancellationToken>())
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
            .RecalculateLastSuperAdminFlags(null, Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        _auditService
            .LogAdminRolesSyncAsync(Arg.Any<AdminRolesSyncAuditEvent>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var handler = CreateHandler();

        var result = await handler.Handle(
            new SyncAdminRolesCommand(
                "admin-token",
                [
                    new RoleAssignmentDto("role-token"),
                    new RoleAssignmentDto("role-token"),
                ]
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        requestedRoleIds.Should().BeEquivalentTo(new[] { roleId });
        insertedRoles.Should().ContainSingle();
        insertedRoles![0].AdminId.Should().Be(adminId);
        insertedRoles[0].RoleId.Should().Be(roleId);
        await _roleRepository.DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _roleRepository.DidNotReceive()
            .GetWithPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        _permissionCache.Received(1).InvalidateAdmin(adminId);
    }

    private SyncAdminRolesCommandHandler CreateHandler()
    {
        return new SyncAdminRolesCommandHandler(
            _adminRepository,
            _roleRepository,
            _idEncryption,
            _currentUser,
            _unitOfWork,
            _auditService,
            _guardianService,
            _permissionCache,
            _localizer
        );
    }
}
