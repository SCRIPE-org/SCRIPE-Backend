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
/// A tenant admin holding only the ordinary user_groups.create permission could previously
/// link ANY role -- including the seeded, TenantId=null SYSTEM_SUPER_ADMIN role -- to a new
/// group with zero validation, silently granting every member of that group full
/// system-super-admin permissions (see AdminRepository's GroupRoles projection). The endpoint
/// also accepted an explicit client-supplied TenantId with no data-scope check at all.
/// These tests cover the new UserGroupRoleAssignmentValidation guard and the new
/// IDataScopeService check, both added to close this gap.
/// </summary>
public sealed class CreateUserGroupCommandHandlerTests
{
    private readonly IUserGroupRepository _repo = Substitute.For<IUserGroupRepository>();
    private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly ITenantQuotaService _quotaService = Substitute.For<ITenantQuotaService>();
    private readonly IDataScopeService _dataScopeService = Substitute.For<IDataScopeService>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly CreateUserGroupCommandHandler _handler;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid RoleId = Guid.NewGuid();

    public CreateUserGroupCommandHandlerTests()
    {
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        _l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        _l.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());

        _idEncryption.TryDecrypt("role-id").Returns(RoleId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => "encrypted-" + ci.Arg<Guid>());
        _dataScopeService.GetAccessibleTenantIdsAsync("user_groups.create", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null); // unrestricted (platform) scope by default
        _quotaService.CanCreateUserGroupAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<string>>>>(),
                Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<CancellationToken, Task<Result<string>>>>().Invoke(CancellationToken.None));

        _handler = new CreateUserGroupCommandHandler(
            _repo, _roleRepository, _unitOfWork, _quotaService, _dataScopeService, _idEncryption, _l);
    }

    private static CreateUserGroupCommand BuildCommand(Guid? tenantId) =>
        new("Group EN", "Group AR", "GRP1", null, null, ["role-id"], tenantId);

    [Fact]
    public async Task Handle_SameTenantRole_GroupAndRoleCreated()
    {
        _roleRepository.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role> { new() { Id = RoleId, Code = "TENANT_ROLE", TenantId = TenantId } });

        var result = await _handler.Handle(BuildCommand(TenantId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _repo.Received(1).AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
        await _repo.Received(1).SetRolesAsync(Arg.Any<Guid>(), Arg.Is<IEnumerable<Guid>>(ids => ids.Contains(RoleId)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SystemSuperAdminRole_Rejected_GroupNotCreated()
    {
        _roleRepository.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role> { new() { Id = RoleId, Code = "SYSTEM_SUPER_ADMIN", TenantId = null } });

        var result = await _handler.Handle(BuildCommand(TenantId), CancellationToken.None);

        result.IsSuccess.Should().BeFalse("SYSTEM_SUPER_ADMIN must never be linkable via group management");
        await _repo.DidNotReceive().AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
        await _repo.DidNotReceive().SetRolesAsync(Arg.Any<Guid>(), Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ForeignTenantRole_Rejected_GroupNotCreated()
    {
        var foreignTenantId = Guid.NewGuid();
        _roleRepository.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role> { new() { Id = RoleId, Code = "TENANT_ROLE", TenantId = foreignTenantId } });

        var result = await _handler.Handle(BuildCommand(TenantId), CancellationToken.None);

        result.IsSuccess.Should().BeFalse("a role belonging to a different tenant must not be linkable");
        await _repo.DidNotReceive().AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_TenantOutsideCallerScope_Rejected()
    {
        _dataScopeService.GetAccessibleTenantIdsAsync("user_groups.create", Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { Guid.NewGuid() }); // caller restricted to a DIFFERENT tenant

        var result = await _handler.Handle(BuildCommand(TenantId), CancellationToken.None);

        result.IsSuccess.Should().BeFalse("a scope-restricted caller must not create a group under an inaccessible tenant");
        await _repo.DidNotReceive().AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_GlobalGroupRequestedByScopeRestrictedCaller_Rejected()
    {
        _dataScopeService.GetAccessibleTenantIdsAsync("user_groups.create", Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { TenantId }); // restricted (not unrestricted/null) scope

        var result = await _handler.Handle(BuildCommand(null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse("a scope-restricted caller must not create a global (TenantId=null) group");
        await _repo.DidNotReceive().AddAsync(Arg.Any<UserGroup>(), Arg.Any<CancellationToken>());
    }
}
