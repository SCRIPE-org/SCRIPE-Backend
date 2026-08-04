using System.Security.Claims;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using NSubstitute;
using Xunit;

namespace Core.Application.Tests;

public class PermissionAuthorizationHandlerTests
{
    private readonly IAdminPermissionCache _permissionCache = Substitute.For<IAdminPermissionCache>();
    private readonly PermissionAuthorizationHandler _sut;

    public PermissionAuthorizationHandlerTests()
    {
        _sut = new PermissionAuthorizationHandler(_permissionCache);
    }

    private static AuthorizationHandlerContext BuildContext(string permission, Guid adminId, Guid tenantId)
    {
        var claims = new[]
        {
            new Claim("admin", "true"),
            new Claim(ClaimTypes.NameIdentifier, adminId.ToString()),
            new Claim("tenantId", tenantId.ToString())
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);
        var requirement = new PermissionRequiredAttribute(permission);
        return new AuthorizationHandlerContext(new[] { requirement }, principal, null);
    }

    /// <summary>
    /// Regression test for the removed "PendingPayment" bypass (NEW-P0-1): billing.manage and
    /// subscriptions.assign used to be granted unconditionally to any admin whose own tenant
    /// was in PendingPayment status, regardless of their actual role permissions — this let a
    /// tenant in that (routine, trivially-reachable) status mutate any other tenant's
    /// subscription and view the platform-wide billing dashboard. Proves the bypass no longer
    /// exists: an admin without the permission in their cache is rejected for these two
    /// permission strings exactly like any other.
    /// </summary>
    [Theory]
    [InlineData("billing.manage")]
    [InlineData("subscriptions.assign")]
    public async Task HandleRequirementAsync_WhenPermissionNotInCache_ShouldNotSucceed_EvenForBillingOrSubscriptionPermissions(
        string permission)
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var context = BuildContext(permission, adminId, tenantId);
        _permissionCache.GetPermissionsAsync(adminId).Returns(new HashSet<string>());

        await _sut.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task HandleRequirementAsync_WhenPermissionNotInCache_ShouldNotSucceed()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var context = BuildContext("admins.create", adminId, tenantId);
        _permissionCache.GetPermissionsAsync(adminId).Returns(new HashSet<string>());

        await _sut.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task HandleRequirementAsync_WhenPermissionInCache_ShouldSucceed()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var context = BuildContext("admins.create", adminId, tenantId);
        _permissionCache.GetPermissionsAsync(adminId).Returns(new HashSet<string> { "admins.create" });

        await _sut.HandleAsync(context);

        context.HasSucceeded.Should().BeTrue();
    }

    [Fact]
    public async Task HandleRequirementAsync_WhenNotAuthenticated_ShouldNotSucceed()
    {
        var requirement = new PermissionRequiredAttribute("admins.create");
        var context = new AuthorizationHandlerContext(new[] { requirement }, new ClaimsPrincipal(), null);

        await _sut.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task HandleRequirementAsync_WhenNotAdmin_ShouldNotSucceed()
    {
        var adminId = Guid.NewGuid();
        var claims = new[]
        {
            new Claim("admin", "false"),
            new Claim(ClaimTypes.NameIdentifier, adminId.ToString()),
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
        var requirement = new PermissionRequiredAttribute("admins.create");
        var context = new AuthorizationHandlerContext(new[] { requirement }, principal, null);

        await _sut.HandleAsync(context);

        context.HasSucceeded.Should().BeFalse();
        await _permissionCache.DidNotReceive().GetPermissionsAsync(Arg.Any<Guid>());
    }
}
