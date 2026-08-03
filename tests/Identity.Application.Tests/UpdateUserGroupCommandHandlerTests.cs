using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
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
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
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

        _handler = new UpdateUserGroupCommandHandler(_repo, _roleRepository, _unitOfWork, _idEncryption, _l);
    }

    private static UpdateUserGroupCommand BuildCommand() =>
        new("group-id", "Updated EN", "Updated AR", null, null, ["role-id"], true);

    [Fact]
    public async Task Handle_SameTenantRole_UpdatesGroupAndRoles()
    {
        var group = new UserGroup { Id = GroupId, TenantId = TenantId, NameEn = "Old", NameAr = "Old" };
        _repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        _roleRepository.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role> { new() { Id = RoleId, Code = "TENANT_ROLE", TenantId = TenantId } });

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        group.NameEn.Should().Be("Updated EN");
        await _repo.Received(1).SetRolesAsync(GroupId, Arg.Is<IEnumerable<Guid>>(ids => ids.Contains(RoleId)), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SystemSuperAdminRole_Rejected_NoScalarOrRoleChangesPersisted()
    {
        var group = new UserGroup { Id = GroupId, TenantId = TenantId, NameEn = "Old", NameAr = "Old" };
        _repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        _roleRepository.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role> { new() { Id = RoleId, Code = "SYSTEM_SUPER_ADMIN", TenantId = null } });

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse("SYSTEM_SUPER_ADMIN must never be linkable via group management");
        await _repo.DidNotReceive().SetRolesAsync(Arg.Any<Guid>(), Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ForeignTenantRole_Rejected()
    {
        var foreignTenantId = Guid.NewGuid();
        var group = new UserGroup { Id = GroupId, TenantId = TenantId, NameEn = "Old", NameAr = "Old" };
        _repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);
        _roleRepository.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role> { new() { Id = RoleId, Code = "TENANT_ROLE", TenantId = foreignTenantId } });

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse("a role belonging to a different tenant must not be linkable");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
