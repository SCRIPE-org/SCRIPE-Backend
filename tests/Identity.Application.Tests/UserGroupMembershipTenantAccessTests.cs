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
    private static readonly Guid AdminId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    [Fact]
    public async Task AddMembers_DeniesNonProtectedCallerForSystemGroup()
    {
        var groups = Substitute.For<IUserGroupRepository>();
        groups.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(CreateGroup(null));
        var admins = Substitute.For<IAdminRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermissionForTenant("user_groups.update", (Guid?)null).Returns(false);
        var handler = new AddMembersToGroupCommandHandler(
            groups,
            admins,
            currentUser,
            CreateEncryption(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new AddMembersToGroupCommand("group", ["admin"]),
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
    public async Task AddMembers_RejectsAdminFromAnotherTenant()
    {
        var groups = Substitute.For<IUserGroupRepository>();
        groups.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(CreateGroup(TenantId));
        var admins = Substitute.For<IAdminRepository>();
        admins
            .GetExistingIdsIgnoreFiltersAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                TenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<Guid>());
        var currentUser = AuthorizedForTenant();
        var handler = new AddMembersToGroupCommandHandler(
            groups,
            admins,
            currentUser,
            CreateEncryption(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new AddMembersToGroupCommand("group", ["admin"]),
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
    public async Task AddMembers_AllowsAdminFromSameTenant()
    {
        var groups = Substitute.For<IUserGroupRepository>();
        groups.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(CreateGroup(TenantId));
        var admins = Substitute.For<IAdminRepository>();
        admins
            .GetExistingIdsIgnoreFiltersAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                TenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns((IReadOnlyList<Guid>)[AdminId]);
        var handler = new AddMembersToGroupCommandHandler(
            groups,
            admins,
            AuthorizedForTenant(),
            CreateEncryption(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new AddMembersToGroupCommand("group", ["admin"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await groups
            .Received(1)
            .AddMembersAsync(
                GroupId,
                Arg.Is<IEnumerable<Guid>>(ids => ids.Contains(AdminId)),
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
            Substitute.For<IAdminRepository>(),
            Substitute.For<ICurrentUser>(),
            CreateEncryption(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new RemoveMemberFromGroupCommand("group", "admin"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await groups
            .DidNotReceive()
            .RemoveMemberAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveMember_RejectsAdminFromAnotherTenant()
    {
        var groups = Substitute.For<IUserGroupRepository>();
        groups.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(CreateGroup(TenantId));
        var admins = Substitute.For<IAdminRepository>();
        admins
            .GetExistingIdsIgnoreFiltersAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                TenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<Guid>());
        var handler = new RemoveMemberFromGroupCommandHandler(
            groups,
            admins,
            AuthorizedForTenant(),
            CreateEncryption(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new RemoveMemberFromGroupCommand("group", "admin"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await groups
            .DidNotReceive()
            .RemoveMemberAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveMember_AllowsAdminFromSameTenant()
    {
        var groups = Substitute.For<IUserGroupRepository>();
        groups.GetByIdAsync(GroupId, Arg.Any<CancellationToken>()).Returns(CreateGroup(TenantId));
        groups.RemoveMemberAsync(GroupId, AdminId, Arg.Any<CancellationToken>()).Returns(true);
        var admins = Substitute.For<IAdminRepository>();
        admins
            .GetExistingIdsIgnoreFiltersAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                TenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns((IReadOnlyList<Guid>)[AdminId]);
        var handler = new RemoveMemberFromGroupCommandHandler(
            groups,
            admins,
            AuthorizedForTenant(),
            CreateEncryption(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new RemoveMemberFromGroupCommand("group", "admin"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await groups.Received(1).RemoveMemberAsync(GroupId, AdminId, Arg.Any<CancellationToken>());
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
        encryption.TryDecrypt("admin").Returns(AdminId);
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
