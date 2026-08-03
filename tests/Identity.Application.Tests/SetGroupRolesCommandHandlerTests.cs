using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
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
        _repo.GetByIdAsync(GroupId, Arg.Any<CancellationToken>())
            .Returns(new UserGroup { Id = GroupId, TenantId = TenantId, NameEn = "G", NameAr = "G" });

        _handler = new SetGroupRolesCommandHandler(_repo, _roleRepository, _idEncryption, _l);
    }

    private static SetGroupRolesCommand BuildCommand() => new("group-id", ["role-id"]);

    [Fact]
    public async Task Handle_SameTenantRole_RolesSet()
    {
        _roleRepository.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role> { new() { Id = RoleId, Code = "TENANT_ROLE", TenantId = TenantId } });

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _repo.Received(1).SetRolesAsync(GroupId, Arg.Is<IEnumerable<Guid>>(ids => ids.Contains(RoleId)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SystemSuperAdminRole_Rejected_RolesNotSet()
    {
        _roleRepository.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role> { new() { Id = RoleId, Code = "SYSTEM_SUPER_ADMIN", TenantId = null } });

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse("SYSTEM_SUPER_ADMIN must never be linkable via group management");
        await _repo.DidNotReceive().SetRolesAsync(Arg.Any<Guid>(), Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ForeignTenantRole_Rejected()
    {
        var foreignTenantId = Guid.NewGuid();
        _roleRepository.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role> { new() { Id = RoleId, Code = "TENANT_ROLE", TenantId = foreignTenantId } });

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse("a role belonging to a different tenant must not be linkable");
        await _repo.DidNotReceive().SetRolesAsync(Arg.Any<Guid>(), Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_NonexistentRole_Rejected()
    {
        _roleRepository.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role>());

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _repo.DidNotReceive().SetRolesAsync(Arg.Any<Guid>(), Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>());
    }
}
