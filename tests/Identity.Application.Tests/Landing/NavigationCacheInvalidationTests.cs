using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Caching;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Admin;
using Identity.Application.Commands.Menu;
using Identity.Application.Commands.Role;
using Identity.Application.DTOs.Menu;
using Identity.Application.DTOs.Role;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Landing;

/// <summary>
/// Regression tests for AuthorizedNavigation cache invalidation, DrillDown vs MembershipMode
/// cache key isolation, and conditional BootstrapAdminPins invalidation.
/// </summary>
public sealed class NavigationCacheInvalidationTests
{
    [Fact]
    public async Task CachingBehavior_BuildScopedCacheKey_DifferentiatesDrillDownAndMembershipContext()
    {
        var cache = Substitute.For<ICacheService>();
        var currentUser = Substitute.For<ICurrentUser>();
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();

        currentUser.IsAuthenticated.Returns(true);
        currentUser.Id.Returns(adminId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.IsSuperAdmin.Returns(false);
        currentUser.IsAdmin.Returns(true);

        var behavior = new CachingBehavior<
            GetAuthorizedNavigationQuery,
            Result<AuthorizedNavigationResponse>
        >(
            cache,
            currentUser,
            NullLogger<
                CachingBehavior<GetAuthorizedNavigationQuery, Result<AuthorizedNavigationResponse>>
            >.Instance
        );

        var expected = Result<AuthorizedNavigationResponse>.Success(
            new AuthorizedNavigationResponse(
                [],
                [],
                [],
                [],
                new Dictionary<string, IReadOnlyList<string>>(),
                []
            )
        );

        currentUser.IsMembershipContext.Returns(false);
        await behavior.Handle(
            new GetAuthorizedNavigationQuery(),
            () => Task.FromResult(expected),
            CancellationToken.None
        );

        currentUser.IsMembershipContext.Returns(true);
        await behavior.Handle(
            new GetAuthorizedNavigationQuery(),
            () => Task.FromResult(expected),
            CancellationToken.None
        );

        var capturedKeys = cache
            .ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(ICacheService.SetAsync))
            .Select(c => (string)c.GetArguments()[0]!)
            .ToList();

        capturedKeys.Should().HaveCount(2);
        capturedKeys[0].Should().Contain(";m=0");
        capturedKeys[1].Should().Contain(";m=1");
        capturedKeys[0].Should().NotBe(capturedKeys[1]);
    }

    [Fact]
    public void IdentityNavigationAffectingCommands_InvalidateAuthorizedNavigationPrefix()
    {
        IInvalidatesCache assignPerms = new AssignPermissionsToRoleCommand(
            "r-1",
            Array.Empty<PermissionAssignment>()
        );
        IInvalidatesCache saveOverride = new SaveMenuOverrideCommand(
            Guid.NewGuid(),
            MenuOverrideScope.Tenant,
            null,
            null,
            null,
            null,
            true
        );
        IInvalidatesCache deleteOverride = new DeleteMenuOverrideCommand(Guid.NewGuid());
        IInvalidatesCache changePwd = new ChangeAdminPasswordCommand("a-1", "old", "NewPass1!");

        assignPerms.CachePrefixesToInvalidate.Should().Contain("AuthorizedNavigation:");
        saveOverride.CachePrefixesToInvalidate.Should().Contain("AuthorizedNavigation:");
        deleteOverride.CachePrefixesToInvalidate.Should().Contain("AuthorizedNavigation:");
        changePwd.CachePrefixesToInvalidate.Should().Contain("AuthorizedNavigation:");
    }

    [Fact]
    public async Task BootstrapAdminPinsCommand_DoesNotFlushCacheOnNoOps_AndInvalidatesOnlyWhenPinInserted()
    {
        typeof(BootstrapAdminPinsCommand)
            .IsAssignableTo(typeof(IInvalidatesCache))
            .Should()
            .BeFalse();

        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var wsId = Guid.NewGuid();

        var currentUser = Substitute.For<ICurrentUser>();
        var workspaceRepo = Substitute.For<IWorkspaceRepository>();
        var menuRepo = Substitute.For<IMenuItemRepository>();
        var pinRepo = Substitute.For<IAdminWorkspacePinRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var features = Substitute.For<IFeatureChecker>();
        var cache = Substitute.For<ICacheService>();

        currentUser.Id.Returns(adminId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.IsSuperAdmin.Returns(true);
        currentUser.Permissions.Returns(Array.Empty<string>());

        var handler = new BootstrapAdminPinsCommandHandler(
            currentUser,
            workspaceRepo,
            menuRepo,
            pinRepo,
            uow,
            features,
            cache
        );

        // 1. Impersonation no-op -> returns false, zero cache flush
        currentUser.IsImpersonating.Returns(true);
        var impResult = await handler.Handle(
            new BootstrapAdminPinsCommand(),
            CancellationToken.None
        );
        impResult.IsSuccess.Should().BeTrue();
        impResult.Value.Should().BeFalse();
        await cache
            .DidNotReceive()
            .RemoveByPrefixAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());

        // 2. Existing pins no-op -> returns false, zero cache flush
        currentUser.IsImpersonating.Returns(false);
        pinRepo.HasAnyPinsAsync(adminId, tenantId, Arg.Any<CancellationToken>()).Returns(true);
        var existingResult = await handler.Handle(
            new BootstrapAdminPinsCommand(),
            CancellationToken.None
        );
        existingResult.IsSuccess.Should().BeTrue();
        existingResult.Value.Should().BeFalse();
        await cache
            .DidNotReceive()
            .RemoveByPrefixAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());

        // 3. New pin persisted -> returns true, invalidates AuthorizedNavigation + Workspaces + MenuItems
        pinRepo.HasAnyPinsAsync(adminId, tenantId, Arg.Any<CancellationToken>()).Returns(false);
        workspaceRepo
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns([
                new Workspace
                {
                    Id = wsId,
                    Key = "admin",
                    NameEn = "Admin",
                    NameAr = "الإدارة",
                    Type = WorkspaceType.Admin,
                    ContextScope = WorkspaceContextScope.Both,
                    SortOrder = 1,
                    IsEnabled = true,
                },
            ]);

        var insertedResult = await handler.Handle(
            new BootstrapAdminPinsCommand(),
            CancellationToken.None
        );
        insertedResult.IsSuccess.Should().BeTrue();
        insertedResult.Value.Should().BeTrue();
        await cache
            .Received(1)
            .RemoveByPrefixAsync("AuthorizedNavigation:", Arg.Any<CancellationToken>());
    }
}
