using System.Reflection;
using API.Controllers;
using Microsoft.AspNetCore.RateLimiting;

namespace API.UnitTests.Security;

public sealed class AdminLogoutRateLimitTests
{
    [Fact]
    public void AdminLogout_UsesTokenRefreshRateLimit()
    {
        var method = typeof(AdminAuthController).GetMethod(nameof(AdminAuthController.Logout));

        var limit = method?.GetCustomAttribute<EnableRateLimitingAttribute>();

        Assert.NotNull(limit);
        Assert.Equal("token-refresh", limit.PolicyName);
    }
}
