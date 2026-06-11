
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Role;
using Identity.Application.DTOs.Role;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class AssignPermissionsToRoleCommandHandlerTests
{
    private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
    private readonly IPermissionRepository _permissionRepository =
        Substitute.For<IPermissionRepository>();
    private readonly IRolePermissionRepository _rolePermissionRepository =
        Substitute.For<IRolePermissionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IRoleAuditService _roleAuditService = Substitute.For<IRoleAuditService>();
    private readonly ITenantGuardianService _guardianService =
        Substitute.For<ITenantGuardianService>();
    private readonly IAdminPermissionCache _permissionCache =
        Substitute.For<IAdminPermissionCache>();
    private readonly ICacheService _cacheService = Substitute.For<ICacheService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    [Fact]
    public async Task Handle_ShouldBatchLoadPermissionsAndCollapseDuplicateAssignments()
    {
        var roleId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var permissionId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var encryptedRoleId = "role-token";
        var encryptedPermissionId = "permission-token";
        IReadOnlyList<Guid>? batchRequestedIds = null;
        IReadOnlyList<RolePermission>? insertedPermissions = null;

        _idEncryption.TryDecrypt(encryptedRoleId).Returns(roleId);
        _idEncryption.TryDecrypt(encryptedPermissionId).Returns(permissionId);
        _currentUser.Id.Returns(Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"));
        _currentUser.Permissions.Returns(new[] { "roles.update" });
        _roleRepository.GetByIdAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(new Role { Id = roleId, Code = "TenantAdmin", NameEn = "Tenant Admin", NameAr = "Tenant Admin" });
        _guardianService.ValidateRolePermissionChange(roleId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _permissionRepository
            .GetByIdsAsync(
                Arg.Do<IEnumerable<Guid>>(ids => batchRequestedIds = ids.ToArray()),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new[]
                {
                    new Permission
                    {
                        Id = permissionId,
                        Resource = "roles",
                        Action = "update",
                    },
                }
            );
        _rolePermissionRepository.GetByRoleIdAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(new List<RolePermission>());
        _roleRepository.RemoveAllPermissionsDirectAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(0);
        _roleRepository
            .AddPermissionsDirectAsync(
                Arg.Do<IEnumerable<RolePermission>>(permissions =>
                    insertedPermissions = permissions.ToArray()
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);
        _roleAuditService
            .LogPermissionsChangeAsync(Arg.Any<RolePermissionsAuditEvent>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        _cacheService.RemoveByPrefixAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var handler = CreateHandler();

        var result = await handler.Handle(
            new AssignPermissionsToRoleCommand(
                encryptedRoleId,
                new[]
                {
                    new PermissionAssignment(encryptedPermissionId, "own_tenant", ["Email"]),
                    new PermissionAssignment(encryptedPermissionId, "own_tenant", ["Email"]),
                }
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        batchRequestedIds.Should().BeEquivalentTo(new[] { permissionId });
        insertedPermissions.Should().ContainSingle();
        insertedPermissions![0].RoleId.Should().Be(roleId);
        insertedPermissions[0].PermissionId.Should().Be(permissionId);
        await _permissionRepository.DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        _permissionCache.Received(1).InvalidateByRole(roleId);
    }

    private AssignPermissionsToRoleCommandHandler CreateHandler()
    {
        return new AssignPermissionsToRoleCommandHandler(
            _roleRepository,
            _permissionRepository,
            _rolePermissionRepository,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _roleAuditService,
            _guardianService,
            _permissionCache,
            _cacheService,
            _localizer
        );
    }
}
