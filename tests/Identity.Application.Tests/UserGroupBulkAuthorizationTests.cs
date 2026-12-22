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
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("foreign-tenant").Returns(ForeignTenantId);
        var handler = new BulkDeleteAllUserGroupsCommandHandler(
            repository,
            Substitute.For<IFeatureChecker>(),
            user,
            CreateLocalizer(),
            Substitute.For<IDataScopeService>(),
            idEncryption: idEncryption
        );
        var request = new BulkUserGroupsFilterRequest(TenantId: "foreign-tenant");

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

    [Fact]
    public async Task BulkOperations_DenyMemberMutatingOwnRestrictingGroup_BeforeRepositoryWrite()
    {
        var memberId = Guid.NewGuid();
        var repository = Substitute.For<IUserGroupRepository>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("group").Returns(GroupId);
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(
                TenantId,
                "Identity.BulkOperations.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([TenantId]);

        var restrictingGroup = new Identity.Domain.Entities.UserGroup
        {
            Id = GroupId,
            TenantId = TenantId,
            UserGroupMemberships =
            [
                new Identity.Domain.Entities.UserGroupMembership
                {
                    Id = Guid.NewGuid(),
                    UserId = memberId,
                    UserGroupId = GroupId,
                },
            ],
            UserGroupRestrictions =
            [
                new Identity.Domain.Entities.UserGroupRestriction
                {
                    Id = Guid.NewGuid(),
                    UserGroupId = GroupId,
                    PermissionCode = "crm.opportunities",
                    RestrictedFieldsJson = "[\"estimatedValue\"]",
                },
            ],
        };
        repository
            .GetByIdWithDetailsAsync(GroupId, Arg.Any<CancellationToken>())
            .Returns(restrictingGroup);
        repository
            .GetPagedAsync(
                1,
                100,
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(([restrictingGroup], 1));
        repository
            .GetGroupsForAdminAsync(memberId, Arg.Any<CancellationToken>())
            .Returns([restrictingGroup]);

        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(memberId);
        user.TenantId.Returns(TenantId);
        user.IsSystemProtectedAdmin.Returns(false);
        user.HasPermissionForTenant("user_groups.delete", TenantId).Returns(true);
        user.HasPermissionForTenant("user_groups.update", TenantId).Returns(true);

        var deleteHandler = new BulkDeleteUserGroupsCommandHandler(
            repository,
            idEncryption,
            featureChecker,
            user,
            CreateLocalizer(),
            dataScopeService: dataScope
        );
        var deactivateHandler = new BulkUpdateUserGroupsStatusCommandHandler(
            repository,
            idEncryption,
            featureChecker,
            user,
            CreateLocalizer(),
            dataScopeService: dataScope
        );
        var deleteAllHandler = new BulkDeleteAllUserGroupsCommandHandler(
            repository,
            featureChecker,
            user,
            CreateLocalizer(),
            dataScope
        );
        var deactivateAllHandler = new BulkUpdateAllUserGroupsStatusCommandHandler(
            repository,
            featureChecker,
            user,
            CreateLocalizer(),
            dataScope
        );

        var del = await deleteHandler.Handle(
            new BulkDeleteUserGroupsCommand(["group"]),
            CancellationToken.None
        );
        var deact = await deactivateHandler.Handle(
            new BulkUpdateUserGroupsStatusCommand(["group"], false),
            CancellationToken.None
        );
        var delAll = await deleteAllHandler.Handle(
            new BulkDeleteAllUserGroupsCommand(new BulkUserGroupsFilterRequest()),
            CancellationToken.None
        );
        var deactAll = await deactivateAllHandler.Handle(
            new BulkUpdateAllUserGroupsStatusCommand(new BulkUserGroupsFilterRequest(), false),
            CancellationToken.None
        );

        del.IsFailure.Should().BeTrue();
        deact.IsFailure.Should().BeTrue();
        delAll.IsFailure.Should().BeTrue();
        deactAll.IsFailure.Should().BeTrue();

        await repository
            .DidNotReceive()
            .BulkDeleteAsync(
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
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
    public async Task BulkDelete_CascadeAdmins_DeniesCallerWhoseLowPriorityRoleExpired()
    {
        var callerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var repository = Substitute.For<IUserGroupRepository>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("group").Returns(GroupId);
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(
                TenantId,
                "Identity.BulkOperations.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([TenantId]);

        var group = new Identity.Domain.Entities.UserGroup
        {
            Id = GroupId,
            TenantId = TenantId,
            UserGroupMemberships =
            [
                new Identity.Domain.Entities.UserGroupMembership
                {
                    Id = Guid.NewGuid(),
                    UserId = memberId,
                    UserGroupId = GroupId,
                },
            ],
        };
        repository.GetByIdWithDetailsAsync(GroupId, Arg.Any<CancellationToken>()).Returns(group);

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetWithRolesAsync(callerId, Arg.Any<CancellationToken>())
            .Returns(
                new Identity.Domain.Entities.User
                {
                    Id = callerId,
                    TenantId = TenantId,
                    UserRoles =
                    [
                        new Identity.Domain.Entities.UserRole
                        {
                            Id = Guid.NewGuid(),
                            UserId = callerId,
                            IsActive = true,
                            ExpiresAt = DateTime.UtcNow.AddMinutes(-10),
                            Role = new Identity.Domain.Entities.Role
                            {
                                Id = Guid.NewGuid(),
                                Priority = 1,
                            },
                        },
                    ],
                }
            );
        adminRepo
            .GetWithRolesAsync(memberId, Arg.Any<CancellationToken>())
            .Returns(
                new Identity.Domain.Entities.User
                {
                    Id = memberId,
                    TenantId = TenantId,
                    UserRoles =
                    [
                        new Identity.Domain.Entities.UserRole
                        {
                            Id = Guid.NewGuid(),
                            UserId = memberId,
                            IsActive = true,
                            Role = new Identity.Domain.Entities.Role
                            {
                                Id = Guid.NewGuid(),
                                Priority = 10,
                            },
                        },
                    ],
                }
            );

        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(callerId);
        user.TenantId.Returns(TenantId);
        user.IsSystemProtectedAdmin.Returns(false);
        user.HasPermissionForTenant("user_groups.delete", TenantId).Returns(true);
        user.HasPermissionForTenant("users.delete", TenantId).Returns(true);

        var handler = new BulkDeleteUserGroupsCommandHandler(
            repository,
            idEncryption,
            featureChecker,
            user,
            CreateLocalizer(),
            adminRepo,
            dataScopeService: dataScope
        );

        var result = await handler.Handle(
            new BulkDeleteUserGroupsCommand(["group"], CascadeAdmins: true),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        await repository
            .DidNotReceive()
            .BulkDeleteAsync(
                Arg.Any<IEnumerable<Guid>>(),
                Arg.Any<bool>(),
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
