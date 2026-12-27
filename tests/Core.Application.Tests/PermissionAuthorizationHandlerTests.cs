using System.Security.Claims;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Microsoft.AspNetCore.Authorization;
using NSubstitute;
using Xunit;

namespace Core.Application.Tests;

public class PermissionAuthorizationHandlerTests
{
    private readonly IUserPermissionCache _permissionCache =
        Substitute.For<IUserPermissionCache>();
    private readonly PermissionAuthorizationHandler _sut;

    public PermissionAuthorizationHandlerTests()
    {
        _sut = new PermissionAuthorizationHandler(_permissionCache);
        // Default: catalog has no PlatformOnly permissions. Tests targeting that
        // defense-in-depth check override this explicitly.
        _permissionCache.GetPlatformOnlyPermissionCodesAsync().Returns(new HashSet<string>());
    }

    private static AuthorizationHandlerContext BuildContext(
        string permission,
        Guid userId,
        Guid tenantId
    )
    {
        var claims = new[]
        {
            new Claim("principal_type", "user"),
            new Claim("operational_user", "true"),
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("tenantId", tenantId.ToString()),
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);
        var requirement = new PermissionRequiredAttribute(permission);
        return new AuthorizationHandlerContext(new[] { requirement }, principal, null);
    }

    /// <summary>Platform-scoped caller: no "tenantId" claim at all (matches how a real
    /// TenantId==null user's token is issued — see UserSecurityService.ExtractTokenData).</summary>
    private static AuthorizationHandlerContext BuildPlatformScopedContext(
        string permission,
        Guid userId
    )
    {
        var claims = new[]
        {
            new Claim("principal_type", "user"),
            new Claim("operational_user", "true"),
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);
        var requirement = new PermissionRequiredAttribute(permission);
        return new AuthorizationHandlerContext(new[] { requirement }, principal, null);
    }

    /// <summary>
    /// Regression test for the removed "PendingPayment" bypass (NEW-P0-1): billing.manage and
    /// subscriptions.assign used to be granted unconditionally to any user whose own tenant
    /// was in PendingPayment status, regardless of their actual role permissions — this let a
    /// tenant in that (routine, trivially-reachable) status mutate any other tenant's
    /// subscription and view the platform-wide billing dashboard. Proves the bypass no longer
    /// exists: a user without the permission in their cache is rejected for these two
    /// permission strings exactly like any other.
    /// </summary>
    [Theory]
    [InlineData("billing.manage")]
    [InlineData("subscriptions.assign")]
    public async Task HandleRequirementAsync_WhenPermissionNotInCache_ShouldNotSucceed_EvenForBillingOrSubscriptionPermissions(
        string permission
    )
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var context = BuildContext(permission, userId, tenantId);
        _permissionCache.GetPermissionsAsync(userId).Returns(new HashSet<string>());

        await _sut.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task HandleRequirementAsync_WhenPermissionNotInCache_ShouldNotSucceed()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var context = BuildContext("users.create", userId, tenantId);
        _permissionCache.GetPermissionsAsync(userId).Returns(new HashSet<string>());

        await _sut.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task HandleRequirementAsync_WhenPermissionInCache_ShouldSucceed()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var context = BuildContext("users.create", userId, tenantId);
        _permissionCache
            .GetPermissionsAsync(userId)
            .Returns(new HashSet<string> { "users.create" });

        await _sut.HandleAsync(context);

        context.HasSucceeded.Should().BeTrue();
    }

    [Fact]
    public async Task HandleRequirementAsync_WhenNotAuthenticated_ShouldNotSucceed()
    {
        var requirement = new PermissionRequiredAttribute("users.create");
        var context = new AuthorizationHandlerContext(
            new[] { requirement },
            new ClaimsPrincipal(),
            null
        );

        await _sut.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task HandleRequirementAsync_WhenNotUser_ShouldNotSucceed()
    {
        var userId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim("operational_user", "false"),
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
        var requirement = new PermissionRequiredAttribute("users.create");
        var context = new AuthorizationHandlerContext(new[] { requirement }, principal, null);

        await _sut.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
        await _permissionCache.DidNotReceive().GetPermissionsAsync(Arg.Any<Guid>());
    }

    /// <summary>
    /// Defense-in-depth regression test for S5-P0-2: TenantPermissionManager already refuses to
    /// GRANT a PlatformOnly permission to a tenant-scoped role, but that's a grant-time filter
    /// only — it does nothing for a role that already carries a stale pre-fix grant. This proves
    /// the authorization handler itself now also refuses a PlatformOnly permission for any caller
    /// that carries a "tenantId" claim, even when that permission is (wrongly) present in their
    /// cached permission set.
    /// </summary>
    [Fact]
    public async Task HandleRequirementAsync_WhenPlatformOnlyPermissionInCache_ButCallerIsTenantScoped_ShouldNotSucceed()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var context = BuildContext("billing.manage", userId, tenantId);
        _permissionCache
            .GetPermissionsAsync(userId)
            .Returns(new HashSet<string> { "billing.manage" });
        _permissionCache
            .GetPlatformOnlyPermissionCodesAsync()
            .Returns(new HashSet<string> { "billing.manage" });

        await _sut.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    /// <summary>
    /// Same PlatformOnly permission, but the caller has no "tenantId" claim at all — a genuine
    /// platform-level user. Must still succeed; the defense-in-depth check must not become a
    /// blanket denial of PlatformOnly permissions.
    /// </summary>
    [Fact]
    public async Task HandleRequirementAsync_WhenPlatformOnlyPermissionInCache_AndCallerIsPlatformScoped_ShouldSucceed()
    {
        var userId = Guid.NewGuid();
        var context = BuildPlatformScopedContext("billing.manage", userId);
        _permissionCache
            .GetPermissionsAsync(userId)
            .Returns(new HashSet<string> { "billing.manage" });
        _permissionCache
            .GetPlatformOnlyPermissionCodesAsync()
            .Returns(new HashSet<string> { "billing.manage" });

        await _sut.HandleAsync(context);

        context.HasSucceeded.Should().BeTrue();
    }
}
