using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Commands.UserGroup;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class UserGroupMembershipTenantAccessTests
{
    private static readonly Guid GroupId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid TenantId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid UserId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    [Fact]
    public async Task AddMembers_DeniesNonProtectedCallerForSystemGroup()
    {
        var groups = Substitute.For<IUserGroupRepository>();
        groups.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(CreateGroup(null));
        var users = Substitute.For<IUserRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermissionForTenant("user_groups.update", (Guid?)null).Returns(false);
        var handler = new AddMembersToGroupCommandHandler(
            groups,
            users,
            currentUser,
            CreateEncryption(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new AddMembersToGroupCommand("group", ["user"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await groups
            .DidNotReceive()
            .AddMembersAsync(
                Arg.Any<Guid>(),
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task AddMembers_RejectsUserFromAnotherTenant()
    {
        var groups = Substitute.For<IUserGroupRepository>();
        groups.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(CreateGroup(TenantId));
        var users = Substitute.For<IUserRepository>();
        users
            .GetExistingIdsIgnoreFiltersAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                TenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<Guid>());
        var currentUser = AuthorizedForTenant();
        var handler = new AddMembersToGroupCommandHandler(
            groups,
            users,
            currentUser,
            CreateEncryption(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new AddMembersToGroupCommand("group", ["user"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await groups
            .DidNotReceive()
            .AddMembersAsync(
                Arg.Any<Guid>(),
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task AddMembers_AllowsUserFromSameTenant()
    {
        var groups = Substitute.For<IUserGroupRepository>();
        groups.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(CreateGroup(TenantId));
        var users = Substitute.For<IUserRepository>();
        users
            .GetExistingIdsIgnoreFiltersAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                TenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns((IReadOnlyList<Guid>)[UserId]);
        var handler = new AddMembersToGroupCommandHandler(
            groups,
            users,
            AuthorizedForTenant(),
            CreateEncryption(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new AddMembersToGroupCommand("group", ["user"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await groups
            .Received(1)
            .AddMembersAsync(
                GroupId,
                Arg.Is<IEnumerable<Guid>>(ids => ids.Contains(UserId)),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task RemoveMember_DeniesNonProtectedCallerForSystemGroup()
    {
        var groups = Substitute.For<IUserGroupRepository>();
        groups.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(CreateGroup(null));
        var handler = new RemoveMemberFromGroupCommandHandler(
            groups,
            Substitute.For<IUserRepository>(),
            Substitute.For<ICurrentUser>(),
            CreateEncryption(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new RemoveMemberFromGroupCommand("group", "user"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await groups
            .DidNotReceive()
            .RemoveMemberAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveMember_RejectsUserFromAnotherTenant()
    {
        var groups = Substitute.For<IUserGroupRepository>();
        groups.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(CreateGroup(TenantId));
        var users = Substitute.For<IUserRepository>();
        users
            .GetExistingIdsIgnoreFiltersAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                TenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<Guid>());
        var handler = new RemoveMemberFromGroupCommandHandler(
            groups,
            users,
            AuthorizedForTenant(),
            CreateEncryption(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new RemoveMemberFromGroupCommand("group", "user"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await groups
            .DidNotReceive()
            .RemoveMemberAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveMember_AllowsUserFromSameTenant()
    {
        var groups = Substitute.For<IUserGroupRepository>();
        groups.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(CreateGroup(TenantId));
        groups.RemoveMemberAsync(GroupId, UserId, Arg.Any<CancellationToken>()).Returns(true);
        var users = Substitute.For<IUserRepository>();
        users
            .GetExistingIdsIgnoreFiltersAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                TenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns((IReadOnlyList<Guid>)[UserId]);
        var handler = new RemoveMemberFromGroupCommandHandler(
            groups,
            users,
            AuthorizedForTenant(),
            CreateEncryption(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new RemoveMemberFromGroupCommand("group", "user"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await groups.Received(1).RemoveMemberAsync(GroupId, UserId, Arg.Any<CancellationToken>());
    }

    private static UserGroup CreateGroup(Guid? tenantId) =>
        new()
        {
            Id = GroupId,
            TenantId = tenantId,
            NameEn = "Group",
            NameAr = "Group",
            Code = "GROUP",
        };

    private static ICurrentUser AuthorizedForTenant()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermissionForTenant("user_groups.update", TenantId).Returns(true);
        return currentUser;
    }

    private static IIdEncryptionService CreateEncryption()
    {
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("group").Returns(GroupId);
        encryption.TryDecrypt("user").Returns(UserId);
        return encryption;
    }

    private static ILocalizer CreateLocalizer()
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        return localizer;
    }
}
