using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Queries.UserGroup;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Queries.UserGroup;

using UserGroup = Identity.Domain.Entities.UserGroup;

public sealed class GetUserGroupsByTenantQueryHandlerTests
{
    private static readonly Guid TenantId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task Handle_DeniesTenantlessCallerWithUnrestrictedScopeBeforeRepositoryRead()
    {
        var repository = Substitute.For<IUserGroupRepository>();
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("tenant").Returns(TenantId);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("user_groups.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("user_groups.view").Returns(true);
        currentUser.CanAccessTenant(TenantId).Returns(false);
        var localizer = Substitute.For<ILocalizer>();
        localizer.NotFound("tenant").Returns("Tenant not found");

        var handler = new GetUserGroupsByTenantQueryHandler(
            repository,
            encryption,
            dataScope,
            currentUser,
            localizer
        );

        var result = await handler.Handle(
            new GetUserGroupsByTenantQuery("tenant"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await repository.DidNotReceive().GetByTenantIdAsync(TenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_AllowsAccessibleTenantWhenScopeIsBounded()
    {
        var repository = Substitute.For<IUserGroupRepository>();
        repository
            .GetByTenantIdAsync(TenantId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<UserGroup>());
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("tenant").Returns(TenantId);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("user_groups.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([TenantId]));
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("user_groups.view").Returns(true);
        currentUser.CanAccessTenant(TenantId).Returns(true);

        var handler = new GetUserGroupsByTenantQueryHandler(
            repository,
            encryption,
            dataScope,
            currentUser,
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new GetUserGroupsByTenantQuery("tenant"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await repository.Received(1).GetByTenantIdAsync(TenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_AllowsProtectedPlatformAdminWithUnrestrictedScope()
    {
        var repository = Substitute.For<IUserGroupRepository>();
        repository
            .GetByTenantIdAsync(TenantId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<UserGroup>());
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("tenant").Returns(TenantId);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("user_groups.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("user_groups.view").Returns(true);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.CanAccessTenant(TenantId).Returns(true);

        var handler = new GetUserGroupsByTenantQueryHandler(
            repository,
            encryption,
            dataScope,
            currentUser,
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new GetUserGroupsByTenantQuery("tenant"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await repository.Received(1).GetByTenantIdAsync(TenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PagedList_DeniesTenantlessCallerWithUnrestrictedScopeForExplicitTenant()
    {
        var repository = Substitute.For<IUserGroupRepository>();
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("tenant").Returns(TenantId);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("user_groups.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("user_groups.view").Returns(true);
        currentUser.CanAccessTenant(TenantId).Returns(false);

        var handler = new GetUserGroupsQueryHandler(repository, encryption, dataScope, currentUser);

        var result = await handler.Handle(
            new GetUserGroupsQuery(TenantId: "tenant"),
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
    public async Task PagedList_AllowsAccessibleTenantWithBoundedScope()
    {
        var repository = Substitute.For<IUserGroupRepository>();
        repository
            .GetPagedAsync(
                1,
                20,
                TenantId,
                null,
                null,
                Arg.Any<IReadOnlyList<Guid>?>(),
                false,
                Arg.Any<CancellationToken>()
            )
            .Returns((Array.Empty<UserGroup>(), 0));
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("tenant").Returns(TenantId);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("user_groups.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([TenantId]));
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("user_groups.view").Returns(true);
        currentUser.CanAccessTenant(TenantId).Returns(true);

        var handler = new GetUserGroupsQueryHandler(repository, encryption, dataScope, currentUser);

        var result = await handler.Handle(
            new GetUserGroupsQuery(TenantId: "tenant"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await repository
            .Received(1)
            .GetPagedAsync(
                1,
                20,
                TenantId,
                null,
                null,
                Arg.Is<IReadOnlyList<Guid>?>(ids => ids!.Contains(TenantId)),
                false,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task PagedList_DeniesTenantlessCallerForPlatformGroupsWithUnrestrictedScope()
    {
        var repository = Substitute.For<IUserGroupRepository>();
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("user_groups.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("user_groups.view").Returns(true);
        currentUser.CanAccessTenant((Guid?)null).Returns(false);

        var handler = new GetUserGroupsQueryHandler(
            repository,
            Substitute.For<IIdEncryptionService>(),
            dataScope,
            currentUser
        );

        var result = await handler.Handle(new GetUserGroupsQuery(), CancellationToken.None);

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
    public async Task PagedList_AllowsProtectedAdminForPlatformGroupsWithUnrestrictedScope()
    {
        var repository = Substitute.For<IUserGroupRepository>();
        repository
            .GetPagedAsync(1, 20, null, null, null, null, false, Arg.Any<CancellationToken>())
            .Returns((Array.Empty<UserGroup>(), 0));
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("user_groups.view", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>(null));
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("user_groups.view").Returns(true);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.CanAccessTenant((Guid?)null).Returns(true);

        var handler = new GetUserGroupsQueryHandler(
            repository,
            Substitute.For<IIdEncryptionService>(),
            dataScope,
            currentUser
        );

        var result = await handler.Handle(new GetUserGroupsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await repository
            .Received(1)
            .GetPagedAsync(1, 20, null, null, null, null, false, Arg.Any<CancellationToken>());
    }
}
