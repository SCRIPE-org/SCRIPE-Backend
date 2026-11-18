using AstraFlow.Mapper;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.DTOs.Role;
using Identity.Application.Queries.Role;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class GetRolePermissionsQueryHandlerTests
{
    private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    private GetRolePermissionsQueryHandler CreateHandler() =>
        new(_roleRepository, _idEncryption, _mapper, _localizer, _currentUser);

    [Fact]
    public async Task Handle_ShouldSupportEncryptedRoleId()
    {
        var roleId = Guid.NewGuid();
        var encryptedId = "encrypted-role-123";
        _idEncryption.TryDecrypt(encryptedId).Returns(roleId);

        var role = new Role
        {
            Id = roleId,
            Code = "Coach",
            NameEn = "Coach",
            NameAr = "Coach",
        };
        var perm = new RolePermission { RoleId = roleId, PermissionId = Guid.NewGuid() };
        role.RolePermissions.Add(perm);

        _roleRepository.GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>()).Returns(role);
        _currentUser.HasPermissionForTenant("roles.view", (Guid?)null).Returns(true);

        var expectedResponses = new List<RolePermissionResponse>
        {
            new(
                perm.PermissionId.ToString(),
                "roles.update",
                null,
                null,
                "own_tenant",
                Array.Empty<string>()
            ),
        };
        _mapper
            .Map<List<RolePermissionResponse>>(Arg.Any<List<RolePermission>>())
            .Returns(expectedResponses);

        var handler = CreateHandler();
        var result = await handler.Handle(
            new GetRolePermissionsQuery(encryptedId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(1);
    }

    [Fact]
    public async Task Handle_ShouldSupportRawGuidRoleIdWithoutEncryption()
    {
        var roleId = Guid.NewGuid();
        var rawGuidString = roleId.ToString();
        // _idEncryption.TryDecrypt will return null for raw GUID, but Guid.TryParse should succeed!
        _idEncryption.TryDecrypt(rawGuidString).Returns((Guid?)null);

        var role = new Role
        {
            Id = roleId,
            Code = "Admin",
            NameEn = "Admin",
            NameAr = "Admin",
        };
        _roleRepository.GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>()).Returns(role);
        _currentUser.HasPermissionForTenant("roles.view", (Guid?)null).Returns(true);
        _mapper
            .Map<List<RolePermissionResponse>>(Arg.Any<List<RolePermission>>())
            .Returns(new List<RolePermissionResponse>());

        var handler = CreateHandler();
        var result = await handler.Handle(
            new GetRolePermissionsQuery(rawGuidString),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _roleRepository
            .Received(1)
            .GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldDenyNonProtectedCallerForGlobalRolePermissions()
    {
        var roleId = Guid.NewGuid();
        var role = new Role
        {
            Id = roleId,
            TenantId = null,
            Code = "System_Role",
        };
        _idEncryption.TryDecrypt("encrypted-role").Returns(roleId);
        _roleRepository.GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>()).Returns(role);
        _currentUser.HasPermissionForTenant("roles.view", (Guid?)null).Returns(false);

        var result = await CreateHandler()
            .Handle(new GetRolePermissionsQuery("encrypted-role"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        _mapper.DidNotReceive().Map<List<RolePermissionResponse>>(Arg.Any<List<RolePermission>>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenRoleIdCannotBeParsedOrDecrypted()
    {
        var invalidId = "not-a-guid-and-cannot-decrypt";
        _idEncryption.TryDecrypt(invalidId).Returns((Guid?)null);

        var handler = CreateHandler();
        var result = await handler.Handle(
            new GetRolePermissionsQuery(invalidId),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(Core.Application.Localization.ErrorCodes.InvalidId);
    }
}
