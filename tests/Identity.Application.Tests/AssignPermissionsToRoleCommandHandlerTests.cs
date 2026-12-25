using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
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
    private readonly ITenantPermissionRepository _tenantPermissionRepository =
        Substitute.For<ITenantPermissionRepository>();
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
    private readonly ICustomFieldRequiredFieldsQuery _requiredFields =
        Substitute.For<ICustomFieldRequiredFieldsQuery>();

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
        _roleRepository
            .GetByIdAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(
                new Role
                {
                    Id = roleId,
                    Code = "TenantAdmin",
                    NameEn = "Tenant Admin",
                    NameAr = "Tenant Admin",
                }
            );
        _guardianService
            .ValidateRolePermissionChange(roleId, Arg.Any<CancellationToken>())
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
        _rolePermissionRepository
            .GetByRoleIdAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(new List<RolePermission>());
        _roleRepository
            .RemoveAllPermissionsDirectAsync(roleId, Arg.Any<CancellationToken>())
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
            .LogPermissionsChangeAsync(
                Arg.Any<RolePermissionsAuditEvent>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.CompletedTask);
        _cacheService
            .RemoveByPrefixAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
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
        await _permissionRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        _permissionCache.Received(1).InvalidateByRole(roleId);
    }

    // -- Tier 1 field-level security, ruling R6, the ROLE-RESTRICTION half (slice 4) --
    //
    // A currently-required custom field may not be added to a role's restricted-field
    // set: a save can never omit it, so a caller holding this role would be unable to
    // save any record of that entity type. These cases pin the guard that rejects the
    // configuration before it can be persisted.

    private static Role SomeRole(Guid roleId) =>
        new()
        {
            Id = roleId,
            Code = "TenantAdmin",
            NameEn = "Tenant Admin",
            NameAr = "Tenant Admin",
        };

    [Fact]
    public async Task Handle_ShouldReject_WhenARestrictedFieldIsCurrentlyRequired()
    {
        var roleId = Guid.NewGuid();
        var permissionId = Guid.NewGuid();
        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _idEncryption.TryDecrypt("permission-token").Returns(permissionId);
        _currentUser.Permissions.Returns(new[] { "person-profiles.update" });
        _roleRepository
            .GetByIdAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(SomeRole(roleId));
        _guardianService
            .ValidateRolePermissionChange(roleId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _permissionRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new[]
                {
                    new Permission
                    {
                        Id = permissionId,
                        Resource = "person-profiles",
                        Action = "update",
                    },
                }
            );
        _requiredFields
            .GetRequiredFieldKeysAsync("person-profiles", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "salary" });

        var handler = CreateHandler();

        var result = await handler.Handle(
            new AssignPermissionsToRoleCommand(
                "role-token",
                new[] { new PermissionAssignment("permission-token", null, ["salary"]) }
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        // Rejected before step 4's nuke-and-pave -- the role's existing permissions
        // must be untouched.
        await _roleRepository
            .DidNotReceive()
            .RemoveAllPermissionsDirectAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSucceed_WhenTheRestrictedFieldIsNotCurrentlyRequired()
    {
        var roleId = Guid.NewGuid();
        var permissionId = Guid.NewGuid();
        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _idEncryption.TryDecrypt("permission-token").Returns(permissionId);
        _currentUser.Permissions.Returns(new[] { "person-profiles.update" });
        _roleRepository
            .GetByIdAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(SomeRole(roleId));
        _guardianService
            .ValidateRolePermissionChange(roleId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _permissionRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new[]
                {
                    new Permission
                    {
                        Id = permissionId,
                        Resource = "person-profiles",
                        Action = "update",
                    },
                }
            );
        _rolePermissionRepository
            .GetByRoleIdAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(new List<RolePermission>());
        _requiredFields
            .GetRequiredFieldKeysAsync("person-profiles", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "some_other_field" });

        var handler = CreateHandler();

        var result = await handler.Handle(
            new AssignPermissionsToRoleCommand(
                "role-token",
                new[] { new PermissionAssignment("permission-token", null, ["salary"]) }
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldNotCheckRequiredFields_WhenNoAssignmentCarriesARestriction()
    {
        var roleId = Guid.NewGuid();
        var permissionId = Guid.NewGuid();
        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _idEncryption.TryDecrypt("permission-token").Returns(permissionId);
        _currentUser.Permissions.Returns(new[] { "person-profiles.update" });
        _roleRepository
            .GetByIdAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(SomeRole(roleId));
        _guardianService
            .ValidateRolePermissionChange(roleId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _permissionRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new[]
                {
                    new Permission
                    {
                        Id = permissionId,
                        Resource = "person-profiles",
                        Action = "update",
                    },
                }
            );
        _rolePermissionRepository
            .GetByRoleIdAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(new List<RolePermission>());

        var handler = CreateHandler();

        var result = await handler.Handle(
            new AssignPermissionsToRoleCommand(
                "role-token",
                new[] { new PermissionAssignment("permission-token", null, null) }
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _requiredFields
            .DidNotReceiveWithAnyArgs()
            .GetRequiredFieldKeysAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenTenantRoleIsAssignedPermissionThatTenantLacks()
    {
        var tenantId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var permissionId = Guid.NewGuid();
        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _idEncryption.TryDecrypt("permission-token").Returns(permissionId);
        _currentUser.Permissions.Returns(new[] { "venues.create" });

        var role = new Role
        {
            Id = roleId,
            TenantId = tenantId,
            Code = "CustomVenueRole",
            NameEn = "Custom Venue Role",
            NameAr = "Custom Venue Role",
        };
        _roleRepository.GetByIdAsync(roleId, Arg.Any<CancellationToken>()).Returns(role);
        _guardianService
            .ValidateRolePermissionChange(roleId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _permissionRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new[]
                {
                    new Permission
                    {
                        Id = permissionId,
                        Resource = "venues",
                        Action = "create",
                        PlatformOnly = false,
                    },
                }
            );

        // Tenant does NOT have permissionId in its active pool
        _tenantPermissionRepository
            .GetPermissionIdsForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new List<Guid>());

        var handler = CreateHandler();

        var result = await handler.Handle(
            new AssignPermissionsToRoleCommand(
                "role-token",
                new[] { new PermissionAssignment("permission-token", null, null) }
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.PermissionEscalation);
    }

    [Fact]
    public async Task Handle_ShouldSucceed_WhenTenantRoleIsAssignedPermissionThatTenantPossesses()
    {
        var tenantId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var permissionId = Guid.NewGuid();
        _idEncryption.TryDecrypt("role-token").Returns(roleId);
        _idEncryption.TryDecrypt("permission-token").Returns(permissionId);
        _currentUser.Permissions.Returns(new[] { "venues.create" });

        var role = new Role
        {
            Id = roleId,
            TenantId = tenantId,
            Code = "CustomVenueRole",
            NameEn = "Custom Venue Role",
            NameAr = "Custom Venue Role",
        };
        _roleRepository.GetByIdAsync(roleId, Arg.Any<CancellationToken>()).Returns(role);
        _guardianService
            .ValidateRolePermissionChange(roleId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _permissionRepository
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new[]
                {
                    new Permission
                    {
                        Id = permissionId,
                        Resource = "venues",
                        Action = "create",
                        PlatformOnly = false,
                    },
                }
            );
        _rolePermissionRepository
            .GetByRoleIdAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(new List<RolePermission>());

        // Tenant DOES have permissionId in its active pool
        _tenantPermissionRepository
            .GetPermissionIdsForTenantAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { permissionId });

        var handler = CreateHandler();

        var result = await handler.Handle(
            new AssignPermissionsToRoleCommand(
                "role-token",
                new[] { new PermissionAssignment("permission-token", null, null) }
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    private AssignPermissionsToRoleCommandHandler CreateHandler()
    {
        _currentUser
            .HasPermissionForTenant("roles.manage_permissions", Arg.Any<Guid?>())
            .Returns(true);
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<bool>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<bool>>>>()(CancellationToken.None)
            );
        return new AssignPermissionsToRoleCommandHandler(
            _roleRepository,
            _permissionRepository,
            _rolePermissionRepository,
            _tenantPermissionRepository,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _roleAuditService,
            _guardianService,
            _permissionCache,
            _cacheService,
            _localizer,
            _requiredFields
        );
    }
}
