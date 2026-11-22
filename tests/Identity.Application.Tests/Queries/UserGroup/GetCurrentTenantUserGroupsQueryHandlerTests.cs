using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Queries.UserGroup;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Queries.UserGroup;

using UserGroup = Identity.Domain.Entities.UserGroup;

public sealed class GetCurrentTenantUserGroupsQueryHandlerTests
{
    [Fact]
    public async Task Handle_DeniesNonProtectedTenantlessCallerFromListingSystemGroups()
    {
        var repository = Substitute.For<IUserGroupRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.HasPermissionForTenant("user_groups.view", (Guid?)null).Returns(false);
        var localizer = Substitute.For<ILocalizer>();
        localizer["auth.forbidden"].Returns("Forbidden");

        var handler = new GetCurrentTenantUserGroupsQueryHandler(
            repository,
            currentUser,
            Substitute.For<IIdEncryptionService>(),
            localizer
        );

        var result = await handler.Handle(
            new GetCurrentTenantUserGroupsQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await repository
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_AllowsProtectedPlatformAdminToListSystemGroups()
    {
        var repository = Substitute.For<IUserGroupRepository>();
        repository
            .GetPagedAsync(1, 20, null, null, null, null, true, Arg.Any<CancellationToken>())
            .Returns((Array.Empty<UserGroup>(), 0));
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.HasPermissionForTenant("user_groups.view", (Guid?)null).Returns(true);

        var handler = new GetCurrentTenantUserGroupsQueryHandler(
            repository,
            currentUser,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new GetCurrentTenantUserGroupsQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await repository
            .Received(1)
            .GetPagedAsync(1, 20, null, null, null, null, true, Arg.Any<CancellationToken>());
    }
}
