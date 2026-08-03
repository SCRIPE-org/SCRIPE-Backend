using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using FluentAssertions;
using Identity.Application.Abstractions;
using Identity.Application.Commands.UserGroup;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

/// <summary>
/// Same gap as CreateUserGroupCommandHandler (unvalidated RoleIds -> SetRolesAsync could link
/// the TenantId=null SYSTEM_SUPER_ADMIN role to any group), but this endpoint's TenantId is
/// already ambient-safe (_currentUser.TenantId) -- only the role validation was missing.
/// </summary>
public sealed class CreateUserGroupForMyTenantCommandHandlerTests
{
    private readonly IUserGroupRepository _repo = Substitute.For<IUserGroupRepository>();
    private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly ITenantQuotaService _quotaService = Substitute.For<ITenantQuotaService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly CreateUserGroupForMyTenantCommandHandler _handler;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid RoleId = Guid.NewGuid();

    public CreateUserGroupForMyTenantCommandHandlerTests()
    {
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");

        _currentUser.TenantId.Returns(TenantId);
        _idEncryption.TryDecrypt("role-id").Returns(RoleId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => "encrypted-" + ci.Arg<Guid>());
        _quotaService.CanCreateUserGroupAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<string>>>>(),
                Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<CancellationToken, Task<Result<string>>>>().Invoke(CancellationToken.None));

        _handler = new CreateUserGroupForMyTenantCommandHandler(
            _repo, _roleRepository, _unitOfWork, _quotaService, _currentUser, _idEncryption, _l);
    }

    private static CreateUserGroupForMyTenantCommand BuildCommand() =>
        new("Group EN", "Group AR", "GRP1", null, null, ["role-id"]);

    [Fact]
    public async Task Handle_SameTenantRole_GroupAndRoleCreated()
    {
        _roleRepository.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role> { new() { Id = RoleId, Code = "TENANT_ROLE", TenantId = TenantId } });

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _repo.Received(1).AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SystemSuperAdminRole_Rejected_GroupNotCreated()
    {
        _roleRepository.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role> { new() { Id = RoleId, Code = "SYSTEM_SUPER_ADMIN", TenantId = null } });

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse("SYSTEM_SUPER_ADMIN must never be linkable via group management");
        await _repo.DidNotReceive().AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ForeignTenantRole_Rejected_GroupNotCreated()
    {
        var foreignTenantId = Guid.NewGuid();
        _roleRepository.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role> { new() { Id = RoleId, Code = "TENANT_ROLE", TenantId = foreignTenantId } });

        var result = await _handler.Handle(BuildCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse("a role belonging to a different tenant must not be linkable");
        await _repo.DidNotReceive().AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
    }
}
