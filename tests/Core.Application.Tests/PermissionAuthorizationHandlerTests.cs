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
    private readonly IServiceProvider _serviceProvider = Substitute.For<IServiceProvider>();
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider = Substitute.For<ISubscriptionStatusProvider>();
    private readonly PermissionAuthorizationHandler _sut;

    public PermissionAuthorizationHandlerTests()
    {
        _sut = new PermissionAuthorizationHandler(_permissionCache, _serviceProvider);
        _serviceProvider.GetService(typeof(ISubscriptionStatusProvider)).Returns(_subscriptionStatusProvider);
    }

    [Theory]
    [InlineData("billing.manage")]
    [InlineData("subscriptions.assign")]
    public async Task HandleRequirementAsync_WhenPendingPayment_ShouldSucceedBypassPermissions(string permission)
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        
        var claims = new[]
        {
            new Claim("admin", "true"),
            new Claim(ClaimTypes.NameIdentifier, adminId.ToString()),
            new Claim("tenantId", tenantId.ToString())
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        var requirement = new PermissionRequiredAttribute(permission);
        var requirements = new[] { requirement };
        var context = new AuthorizationHandlerContext(requirements, principal, null);

        _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantSubscriptionInfo("PendingPayment", "Pro Edition", null, null, 0));

        // Act
        await _sut.HandleAsync(context);

        // Assert
        context.HasSucceeded.Should().BeTrue();
    }

    [Fact]
    public async Task HandleRequirementAsync_WhenOtherPermissionAndPendingPayment_ShouldNotSucceedBypass()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        
        var claims = new[]
        {
            new Claim("admin", "true"),
            new Claim(ClaimTypes.NameIdentifier, adminId.ToString()),
            new Claim("tenantId", tenantId.ToString())
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        var requirement = new PermissionRequiredAttribute("admins.create");
        var requirements = new[] { requirement };
        var context = new AuthorizationHandlerContext(requirements, principal, null);

        _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantSubscriptionInfo("PendingPayment", "Pro Edition", null, null, 0));
        _permissionCache.GetPermissionsAsync(adminId).Returns(new HashSet<string>());

        // Act
        await _sut.HandleAsync(context);

        // Assert
        context.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task HandleRequirementAsync_WhenActiveSubscription_ShouldNotSucceedBypass()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        
        var claims = new[]
        {
            new Claim("admin", "true"),
            new Claim(ClaimTypes.NameIdentifier, adminId.ToString()),
            new Claim("tenantId", tenantId.ToString())
        };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        var requirement = new PermissionRequiredAttribute("billing.manage");
        var requirements = new[] { requirement };
        var context = new AuthorizationHandlerContext(requirements, principal, null);

        _subscriptionStatusProvider.GetTenantSubscriptionInfoAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantSubscriptionInfo("Active", "Pro Edition", null, null, 0));
        _permissionCache.GetPermissionsAsync(adminId).Returns(new HashSet<string>());

        // Act
        await _sut.HandleAsync(context);

        // Assert
        context.HasSucceeded.Should().BeFalse();
    }
}
