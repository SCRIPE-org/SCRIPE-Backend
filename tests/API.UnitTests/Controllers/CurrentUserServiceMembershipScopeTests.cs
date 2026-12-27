using System.Security.Claims;
using API.Middleware;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Constants;
using Core.Application.DataExchange;
using Core.Application.Localization;
using Core.Application.Security;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using IWorkItemRepo = WorkManagement.Domain.Interfaces.IWorkItemRepository;
using WorkItemEntity = WorkManagement.Domain.Entities.WorkItem;

namespace API.UnitTests.Controllers;

public sealed class CurrentUserServiceMembershipScopeTests
{
    private readonly Guid _homeTenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly Guid _memberTenantId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private readonly Guid _childOfMemberTenantId = Guid.Parse(
        "33333333-3333-3333-3333-333333333333"
    );

    [Fact]
    public async Task MembershipMode_SuppressesIncludeChildTenants_AndBlocksDescendantAccessAcrossCurrentUserAndDataScope()
    {
        var userId = Guid.NewGuid();
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Tenant-Scope"] = "Hierarchy";
        context.Items[TenantContextRequestItemKeys.ValidatedTenantId] = _memberTenantId;
        context.Items[TenantContextRequestItemKeys.ValidatedContextMode] =
            TenantContextRequestItemKeys.MembershipMode;
        context.Items[TenantContextRequestItemKeys.EffectiveRoles] = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            "MEMBER_MANAGER",
        };
        context.Items[TenantContextRequestItemKeys.EffectivePermissions] = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            "identity_context.switch",
            "crm.leads.view",
        };
        context.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim("tenantId", _homeTenantId.ToString()),
                    new Claim("hierarchy_path", $"/{_homeTenantId}/"),
                    new Claim("principal_type", "user"),
                    new Claim("operational_user", "true"),
                },
                "Bearer"
            )
        );

        var httpContextAccessor = Substitute.For<IHttpContextAccessor>();
        httpContextAccessor.HttpContext.Returns(context);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        var permissionCache = Substitute.For<IUserPermissionCache>();
        var cachedPerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "identity_context.switch",
            "crm.leads.view",
        };
        permissionCache
            .TryGetCachedPermissions(userId, out Arg.Any<HashSet<string>>()!)
            .Returns(x =>
            {
                x[1] = cachedPerms;
                return true;
            });

        var hierarchyService = Substitute.For<ITenantHierarchyService>();
        hierarchyService
            .GetHierarchyPathAsync(_childOfMemberTenantId, Arg.Any<CancellationToken>())
            .Returns($"/{_memberTenantId}/{_childOfMemberTenantId}/");
        hierarchyService
            .GetDescendantIdsAsync(_memberTenantId, Arg.Any<CancellationToken>())
            .Returns(new[] { _childOfMemberTenantId });

        var currentUser = new CurrentUserService(
            httpContextAccessor,
            Substitute.For<ILogger<CurrentUserService>>(),
            idEncryption,
            permissionCache,
            hierarchyService
        );
        var dataScopeService = new DataScopeService(currentUser, hierarchyService);

        currentUser.IsMembershipContext.Should().BeTrue();
        currentUser.ContextTenantId.Should().Be(_memberTenantId);
        currentUser.IncludeChildTenants.Should().BeFalse();
        currentUser.CanAccessTenant(_memberTenantId).Should().BeTrue();
        currentUser.CanAccessTenant(_childOfMemberTenantId).Should().BeFalse();
        currentUser.CanAccessTenant(_homeTenantId).Should().BeFalse();

        var accessibleIds = await dataScopeService.GetAccessibleTenantIdsAsync("crm.leads.view");
        accessibleIds.Should().BeEquivalentTo([_memberTenantId]);
        await hierarchyService
            .DidNotReceive()
            .GetDescendantIdsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DrillDownMode_RetainsDescendantScope_InDataScopeService()
    {
        var userId = Guid.NewGuid();
        var context = new DefaultHttpContext();
        context.Items[TenantContextRequestItemKeys.ValidatedTenantId] = _memberTenantId;
        context.Items[TenantContextRequestItemKeys.ValidatedContextMode] =
            TenantContextRequestItemKeys.DrillDownMode;
        context.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim("tenantId", _homeTenantId.ToString()),
                    new Claim("hierarchy_path", $"/{_homeTenantId}/"),
                    new Claim("principal_type", "user"),
                    new Claim("operational_user", "true"),
                },
                "Bearer"
            )
        );

        var httpContextAccessor = Substitute.For<IHttpContextAccessor>();
        httpContextAccessor.HttpContext.Returns(context);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        var permissionCache = Substitute.For<IUserPermissionCache>();
        var cachedPerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "tenants.drill_down",
            "crm.leads.view",
        };
        permissionCache
            .TryGetCachedPermissions(userId, out Arg.Any<HashSet<string>>()!)
            .Returns(x =>
            {
                x[1] = cachedPerms;
                return true;
            });

        var hierarchyService = Substitute.For<ITenantHierarchyService>();
        hierarchyService
            .GetDescendantIdsAsync(_memberTenantId, Arg.Any<CancellationToken>())
            .Returns(new[] { _childOfMemberTenantId });

        var currentUser = new CurrentUserService(
            httpContextAccessor,
            Substitute.For<ILogger<CurrentUserService>>(),
            idEncryption,
            permissionCache,
            hierarchyService
        );
        var dataScopeService = new DataScopeService(currentUser, hierarchyService);

        currentUser.IsMembershipContext.Should().BeFalse();
        currentUser.ContextTenantId.Should().Be(_memberTenantId);

        var accessibleIds = await dataScopeService.GetAccessibleTenantIdsAsync("crm.leads.view");
        accessibleIds.Should().BeEquivalentTo([_memberTenantId, _childOfMemberTenantId]);
    }

    [Fact]
    public void MembershipMode_DoesNotLeakHomeTenantOwnScope_WhenTargetMembershipHasNoOwnScope()
    {
        var userId = Guid.NewGuid();
        var context = new DefaultHttpContext();
        context.Items[TenantContextRequestItemKeys.ValidatedTenantId] = _memberTenantId;
        context.Items[TenantContextRequestItemKeys.ValidatedContextMode] =
            TenantContextRequestItemKeys.MembershipMode;
        context.Items[TenantContextRequestItemKeys.EffectiveRoles] = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            "MEMBER_MANAGER",
        };
        context.Items[TenantContextRequestItemKeys.EffectivePermissions] = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase
        )
        {
            "work-items.view",
        };
        context.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim("tenantId", _homeTenantId.ToString()),
                    new Claim("principal_type", "user"),
                    new Claim("operational_user", "true"),
                ],
                "Bearer"
            )
        );

        var httpContextAccessor = Substitute.For<IHttpContextAccessor>();
        httpContextAccessor.HttpContext.Returns(context);

        var permissionCache = Substitute.For<IUserPermissionCache>();
        permissionCache
            .GetPermissionScopesAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["work-items.view"] = "own",
                }
            );

        var currentUser = new CurrentUserService(
            httpContextAccessor,
            Substitute.For<ILogger<CurrentUserService>>(),
            Substitute.For<IIdEncryptionService>(),
            permissionCache
        );

        currentUser.PermissionScopes.Should().NotContainKey("work-items.view");
        permissionCache
            .DidNotReceive()
            .GetPermissionScopesAsync(userId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TenantContextMiddleware_PopulatesAndClearsEffectivePermissionScopes_AndEnforcesTargetOwnScope()
    {
        var userId = Guid.NewGuid();
        var otherCreatorId = Guid.NewGuid();
        var ownWorkItemId = Guid.NewGuid();
        var otherWorkItemId = Guid.NewGuid();

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-member").Returns(_memberTenantId);
        idEncryption.TryDecrypt("enc-own-item").Returns(ownWorkItemId);
        idEncryption.TryDecrypt("enc-other-item").Returns(otherWorkItemId);
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>():N}");

        var tenantHierarchy = Substitute.For<ITenantHierarchyService>();
        var grantVerifier = Substitute.For<ITenantContextGrantVerifier>();

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(_memberTenantId, Arg.Any<CancellationToken>()).Returns(true);

        var membershipResolver = Substitute.For<ITenantMembershipContextResolver>();
        membershipResolver
            .ResolveAsync(userId, _memberTenantId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantMembershipSecurityContext(
                    ["SUPPORT_OWN"],
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "work-items.view" },
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["work-items.view"] = "own",
                    }
                )
            );

        var services = new ServiceCollection();
        services.AddSingleton(tenantRepo);
        services.AddSingleton(membershipResolver);
        var provider = services.BuildServiceProvider();

        // Home-tenant permission cache grants broad access on work-items.view and "own" on crm.leads.view:
        // MembershipMode MUST apply target-tenant "own" to work-items.view and NEVER leak home-tenant scopes.
        var permissionCache = Substitute.For<IUserPermissionCache>();
        permissionCache
            .GetPermissionScopesAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["work-items.view"] = "all",
                    ["crm.leads.view"] = "own",
                }
            );

        var callerPrincipal = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim("tenantId", _homeTenantId.ToString()),
                    new Claim("principal_type", "user"),
                    new Claim("operational_user", "true"),
                ],
                "Bearer"
            )
        );

        var middlewareCaller = Substitute.For<ICurrentUser>();
        middlewareCaller.Id.Returns(userId);
        middlewareCaller.HasPermission("tenants.drill_down").Returns(false);
        middlewareCaller.HasPermission("identity_context.switch").Returns(true);

        var workItemRepo = Substitute.For<IWorkItemRepo>();
        workItemRepo
            .GetByIdAsync(ownWorkItemId, Arg.Any<CancellationToken>())
            .Returns(
                new WorkItemEntity
                {
                    Id = ownWorkItemId,
                    TenantId = _memberTenantId,
                    Title = "My Task",
                    CreatedBy = userId,
                }
            );
        workItemRepo
            .GetByIdAsync(otherWorkItemId, Arg.Any<CancellationToken>())
            .Returns(
                new WorkItemEntity
                {
                    Id = otherWorkItemId,
                    TenantId = _memberTenantId,
                    Title = "Colleague Task",
                    CreatedBy = otherCreatorId,
                }
            );

        var localizer = Substitute.For<ILocalizer>();
        localizer.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        localizer.NotFound(Arg.Any<string>()).Returns("not_found");

        IReadOnlyDictionary<string, string>? observedScopesInsideNext = null;
        Result<global::WorkManagement.Application.DTOs.WorkItemResponse>? ownResult = null;
        Result<global::WorkManagement.Application.DTOs.WorkItemResponse>? otherResult = null;

        var middleware = new TenantContextMiddleware(
            async ctx =>
            {
                var accessor = Substitute.For<IHttpContextAccessor>();
                accessor.HttpContext.Returns(ctx);

                var scopedCurrentUser = new CurrentUserService(
                    accessor,
                    NullLogger<CurrentUserService>.Instance,
                    idEncryption,
                    permissionCache
                );

                observedScopesInsideNext = scopedCurrentUser.PermissionScopes;

                var handler =
                    new global::WorkManagement.Application.Queries.GetWorkItemByIdQueryHandler(
                        workItemRepo,
                        idEncryption,
                        new SecureIdMapper(new ScripeSecureIdCodec(idEncryption)),
                        localizer,
                        scopedCurrentUser
                    );

                ownResult = await handler.Handle(
                    new global::WorkManagement.Application.Queries.GetWorkItemByIdQuery(
                        "enc-own-item"
                    ),
                    CancellationToken.None
                );
                otherResult = await handler.Handle(
                    new global::WorkManagement.Application.Queries.GetWorkItemByIdQuery(
                        "enc-other-item"
                    ),
                    CancellationToken.None
                );
            },
            NullLogger<TenantContextMiddleware>.Instance
        );

        var context = new DefaultHttpContext { User = callerPrincipal, RequestServices = provider };
        context.Request.Headers["X-Tenant-Context"] = "enc-member";

        await middleware.InvokeAsync(
            context,
            middlewareCaller,
            idEncryption,
            tenantHierarchy,
            grantVerifier
        );

        context
            .Items.ContainsKey(TenantContextRequestItemKeys.EffectivePermissionScopes)
            .Should()
            .BeTrue();
        observedScopesInsideNext.Should().NotBeNull();
        observedScopesInsideNext!["work-items.view"].Should().Be("own");
        observedScopesInsideNext.Should().NotContainKey("crm.leads.view");
        ownResult!.IsSuccess.Should().BeTrue();
        otherResult!.IsFailure.Should().BeTrue();
        otherResult.Error.Code.Should().Be(ErrorCodes.NotFound);
        await permissionCache
            .DidNotReceive()
            .GetPermissionScopesAsync(userId, Arg.Any<CancellationToken>());

        // Next request on the same HttpContext without X-Tenant-Context clears EffectivePermissionScopes.
        context.Request.Headers.Remove("X-Tenant-Context");
        var resetMiddleware = new TenantContextMiddleware(
            _ => Task.CompletedTask,
            NullLogger<TenantContextMiddleware>.Instance
        );
        await resetMiddleware.InvokeAsync(
            context,
            middlewareCaller,
            idEncryption,
            tenantHierarchy,
            grantVerifier
        );

        context
            .Items.ContainsKey(TenantContextRequestItemKeys.EffectivePermissionScopes)
            .Should()
            .BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AmbientMode_WithNullPermissionScopes_NeverFallsThroughToHomePermissionCache(
        bool isMembershipContext
    )
    {
        var userId = Guid.NewGuid();
        var permissionCache = Substitute.For<IUserPermissionCache>();
        permissionCache
            .GetPermissionScopesAsync(userId, Arg.Any<CancellationToken>())
            .Returns(
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["work-items.view"] = "own",
                }
            );

        var httpContextAccessor = Substitute.For<IHttpContextAccessor>();
        httpContextAccessor.HttpContext.Returns((HttpContext?)null);

        var currentUser = new CurrentUserService(
            httpContextAccessor,
            NullLogger<CurrentUserService>.Instance,
            Substitute.For<IIdEncryptionService>(),
            permissionCache
        );

        var snapshot = new DataTransferActorSnapshot(
            UserId: userId,
            Username: "worker.user",
            IsOperationalUser: true,
            IsSuperUser: false,
            IsSystemProtectedUser: true,
            ClaimTenantId: _homeTenantId,
            ContextTenantId: isMembershipContext ? _memberTenantId : _homeTenantId,
            TenantHierarchyPath: $"/{_homeTenantId}/",
            IncludeChildTenants: false,
            IpAddress: null,
            UserAgent: null,
            Roles: ["MANAGER"],
            Permissions: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "work-items.view",
            },
            IsMembershipContext: isMembershipContext,
            PermissionScopes: null
        );

        using var _ = DataExchangeAmbientContext.Begin(snapshot);

        currentUser.PermissionScopes.Should().BeEmpty();
        permissionCache
            .DidNotReceive()
            .GetPermissionScopesAsync(userId, Arg.Any<CancellationToken>());
        if (isMembershipContext)
        {
            currentUser.IsSystemProtectedUser.Should().BeFalse();
        }
        else
        {
            currentUser.IsSystemProtectedUser.Should().BeTrue();
        }
    }

    [Fact]
    public void HttpMembershipMode_SuppressesIsSystemProtectedUser_EvenWhenCacheReportsTrue()
    {
        var userId = Guid.NewGuid();
        var context = new DefaultHttpContext();
        context.Items[TenantContextRequestItemKeys.ValidatedTenantId] = _memberTenantId;
        context.Items[TenantContextRequestItemKeys.ValidatedContextMode] =
            TenantContextRequestItemKeys.MembershipMode;
        context.User = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim("tenantId", _homeTenantId.ToString()),
                    new Claim("principal_type", "user"),
                    new Claim("operational_user", "true"),
                ],
                "Bearer"
            )
        );

        var httpContextAccessor = Substitute.For<IHttpContextAccessor>();
        httpContextAccessor.HttpContext.Returns(context);

        var permissionCache = Substitute.For<IUserPermissionCache>();
        permissionCache
            .TryGetCachedIsSystemProtectedUser(userId, out Arg.Any<bool>())
            .Returns(ci =>
            {
                ci[1] = true;
                return true;
            });

        var currentUser = new CurrentUserService(
            httpContextAccessor,
            NullLogger<CurrentUserService>.Instance,
            Substitute.For<IIdEncryptionService>(),
            permissionCache
        );

        currentUser.IsMembershipContext.Should().BeTrue();
        currentUser.IsSystemProtectedUser.Should().BeFalse();
        currentUser.IsSuperUser.Should().BeFalse();
    }
}
