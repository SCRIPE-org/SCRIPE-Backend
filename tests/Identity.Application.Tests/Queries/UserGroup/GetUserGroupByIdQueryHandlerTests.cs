using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Queries.UserGroup;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Queries.UserGroup;

using UserGroup = Identity.Domain.Entities.UserGroup;

public sealed class GetUserGroupByIdQueryHandlerTests
{
    private static readonly Guid GroupId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public async Task Handle_DeniesNonProtectedCallerForSystemGroupDetails()
    {
        var repository = Substitute.For<IUserGroupRepository>();
        repository
            .GetByIdWithDetailsAsync(GroupId, Arg.Any<CancellationToken>())
            .Returns(CreateSystemGroup());
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("group").Returns(GroupId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermissionForTenant("user_groups.view", (Guid?)null).Returns(false);

        var handler = new GetUserGroupByIdQueryHandler(
            repository,
            encryption,
            currentUser,
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new GetUserGroupByIdQuery("group"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_AllowsProtectedCallerForSystemGroupDetails()
    {
        var repository = Substitute.For<IUserGroupRepository>();
        repository
            .GetByIdWithDetailsAsync(GroupId, Arg.Any<CancellationToken>())
            .Returns(CreateSystemGroup());
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("group").Returns(GroupId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermissionForTenant("user_groups.view", (Guid?)null).Returns(true);

        var handler = new GetUserGroupByIdQueryHandler(
            repository,
            encryption,
            currentUser,
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new GetUserGroupByIdQuery("group"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    private static UserGroup CreateSystemGroup() =>
        new()
        {
            Id = GroupId,
            NameEn = "System group",
            NameAr = "System group",
            Code = "SYSTEM_GROUP",
            TenantId = null,
        };

    private static ILocalizer CreateLocalizer()
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        localizer["entity.notFound", Arg.Any<object>()].Returns("Not found");
        localizer["entity.invalidId", Arg.Any<object>()].Returns("Invalid ID");
        return localizer;
    }
}
