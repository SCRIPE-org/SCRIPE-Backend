using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Commands.UserGroup;
using Identity.Application.DTOs.UserGroup;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class UserGroupBulkAuthorizationTests
{
    private static readonly Guid TenantId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid ForeignTenantId = Guid.Parse(
        "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"
    );
    private static readonly Guid GroupId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    [Fact]
    public async Task BulkDelete_DeniesTenantlessNonProtectedCallerBeforeRepositoryWrite()
    {
        var repository = Substitute.For<IUserGroupRepository>();
        var user = Substitute.For<ICurrentUser>();
        var handler = new BulkDeleteUserGroupsCommandHandler(
            repository,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IFeatureChecker>(),
            user,
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new BulkDeleteUserGroupsCommand(["group"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await repository
            .DidNotReceive()
            .BulkDeleteAsync(
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task BulkUpdate_DeniesTenantlessNonProtectedCallerBeforeRepositoryWrite()
    {
        var repository = Substitute.For<IUserGroupRepository>();
        var handler = new BulkUpdateUserGroupsStatusCommandHandler(
            repository,
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IFeatureChecker>(),
            Substitute.For<ICurrentUser>(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new BulkUpdateUserGroupsStatusCommand(["group"], false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await repository
            .DidNotReceive()
            .BulkUpdateStatusAsync(
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<bool>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task BulkDeleteAll_DeniesTenantlessNonProtectedCallerBeforeBroadQuery()
    {
        var repository = Substitute.For<IUserGroupRepository>();
        var handler = new BulkDeleteAllUserGroupsCommandHandler(
            repository,
            Substitute.For<IFeatureChecker>(),
            Substitute.For<ICurrentUser>(),
            CreateLocalizer(),
            Substitute.For<IDataScopeService>()
        );

        var result = await handler.Handle(
            new BulkDeleteAllUserGroupsCommand(new BulkUserGroupsFilterRequest()),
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
    public async Task BulkUpdateAll_DeniesTenantlessNonProtectedCallerBeforeBroadQuery()
    {
        var repository = Substitute.For<IUserGroupRepository>();
        var handler = new BulkUpdateAllUserGroupsStatusCommandHandler(
            repository,
            Substitute.For<IFeatureChecker>(),
            Substitute.For<ICurrentUser>(),
            CreateLocalizer(),
            Substitute.For<IDataScopeService>()
        );

        var result = await handler.Handle(
            new BulkUpdateAllUserGroupsStatusCommand(new BulkUserGroupsFilterRequest(), false),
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
    public async Task BulkDeleteAll_DeniesExplicitTenantOutsideCallerAccess()
    {
        var repository = Substitute.For<IUserGroupRepository>();
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(TenantId);
        user.HasPermissionForTenant("user_groups.delete", ForeignTenantId).Returns(false);
        var handler = new BulkDeleteAllUserGroupsCommandHandler(
            repository,
            Substitute.For<IFeatureChecker>(),
            user,
            CreateLocalizer(),
            Substitute.For<IDataScopeService>()
        );
        var request = new BulkUserGroupsFilterRequest(TenantId: ForeignTenantId.ToString());

        var result = await handler.Handle(
            new BulkDeleteAllUserGroupsCommand(request),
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
    public async Task BulkUpdateAllReadsInPagesOfAtMostOneHundred()
    {
        var repository = Substitute.For<IUserGroupRepository>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(
                TenantId,
                "Identity.BulkOperations.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(TenantId);
        currentUser.HasPermissionForTenant("user_groups.update", TenantId).Returns(true);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("user_groups.update", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>)[TenantId]);
        var accessibleTenantIds = (IReadOnlyList<Guid>)[TenantId];
        var firstPage = Enumerable
            .Range(0, 100)
            .Select(_ => new Identity.Domain.Entities.UserGroup
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
            })
            .ToArray();
        repository
            .GetPagedAsync(
                1,
                100,
                null,
                null,
                null,
                Arg.Is<IReadOnlyList<Guid>?>(ids =>
                    ids != null && ids.SequenceEqual(accessibleTenantIds)
                ),
                false,
                Arg.Any<CancellationToken>()
            )
            .Returns((firstPage, 100));
        repository
            .GetPagedAsync(
                2,
                100,
                null,
                null,
                null,
                Arg.Is<IReadOnlyList<Guid>?>(ids =>
                    ids != null && ids.SequenceEqual(accessibleTenantIds)
                ),
                false,
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<Identity.Domain.Entities.UserGroup>(), 100));

        var handler = new BulkUpdateAllUserGroupsStatusCommandHandler(
            repository,
            featureChecker,
            currentUser,
            CreateLocalizer(),
            dataScope
        );

        var result = await handler.Handle(
            new BulkUpdateAllUserGroupsStatusCommand(new BulkUserGroupsFilterRequest(), false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await repository
            .Received(2)
            .GetPagedAsync(
                Arg.Any<int>(),
                100,
                null,
                null,
                null,
                Arg.Is<IReadOnlyList<Guid>?>(ids =>
                    ids != null && ids.SequenceEqual(accessibleTenantIds)
                ),
                false,
                Arg.Any<CancellationToken>()
            );
        await repository
            .Received(1)
            .BulkUpdateStatusAsync(
                Arg.Is<IEnumerable<Guid>>(ids => ids.Count() == 100),
                false,
                false,
                Arg.Any<CancellationToken>()
            );
    }

    private static ILocalizer CreateLocalizer()
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        return localizer;
    }
}
